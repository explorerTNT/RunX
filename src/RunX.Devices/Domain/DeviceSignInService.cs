using RunX.Devices.Ports;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.Devices.Domain;

/// <summary>
/// Сценарий входа по ключу устройства. Устройство подписывает сообщение (префикс, затем байты
/// вызова) подписью ECDSA P-256 в DER. Вызов гасится до проверки подписи: одноразовый вызов
/// расходуется и неудачной попыткой, поэтому подпись по одному вызову не подбирается. После
/// проверки создаётся сессия вида <c>Device</c>, запоминается за устройством и обновляется
/// время его последней активности.
/// </summary>
public sealed class DeviceSignInService
{
    private readonly IDeviceRepository _devices;
    private readonly IDeviceChallengeStore _challenges;
    private readonly IDeviceSessionStore _deviceSessions;
    private readonly IDeviceKeyVerifier _keyVerifier;
    private readonly IAccountDirectory _accounts;
    private readonly ISessionIssuer _sessionIssuer;
    private readonly IIdentityClock _clock;
    private readonly IDeviceAudit _audit;

    /// <summary>Создаёт сценарий входа по ключу.</summary>
    public DeviceSignInService(
        IDeviceRepository devices,
        IDeviceChallengeStore challenges,
        IDeviceSessionStore deviceSessions,
        IDeviceKeyVerifier keyVerifier,
        IAccountDirectory accounts,
        ISessionIssuer sessionIssuer,
        IIdentityClock clock,
        IDeviceAudit audit)
    {
        ArgumentNullException.ThrowIfNull(devices);
        ArgumentNullException.ThrowIfNull(challenges);
        ArgumentNullException.ThrowIfNull(deviceSessions);
        ArgumentNullException.ThrowIfNull(keyVerifier);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(sessionIssuer);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(audit);

        _devices = devices;
        _challenges = challenges;
        _deviceSessions = deviceSessions;
        _keyVerifier = keyVerifier;
        _accounts = accounts;
        _sessionIssuer = sessionIssuer;
        _clock = clock;
        _audit = audit;
    }

    /// <summary>Проверяет подпись по вызову и возвращает устройство с выданной сессией вида <c>Device</c>.</summary>
    /// <remarks>
    /// Ошибки: <see cref="DevicesError.ChallengeUnknown"/>, <see cref="DevicesError.ChallengeExpired"/>,
    /// <see cref="DevicesError.ChallengeUsed"/>, <see cref="DevicesError.InvalidSignature"/>,
    /// <see cref="DevicesError.DeviceUnknown"/> (устройство неизвестно, отозвано или аккаунт не активен).
    /// </remarks>
    public async Task<DevicesResult<DeviceSignInResult>> SignInAsync(
        ulong challengeId,
        ReadOnlyMemory<byte> signature,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = _clock.UtcNow;

        var challenge = challengeId == 0 ? null : await _challenges.FindAsync(challengeId, cancellationToken);
        if (challenge is null)
        {
            return await RejectAsync(DevicesError.ChallengeUnknown, challengeId, null, null, now, cancellationToken);
        }

        if (challenge.IsConsumed)
        {
            return await RejectAsync(DevicesError.ChallengeUsed, challengeId, challenge.DeviceId, null, now, cancellationToken);
        }

        if (challenge.IsExpiredAt(now))
        {
            return await RejectAsync(DevicesError.ChallengeExpired, challengeId, challenge.DeviceId, null, now, cancellationToken);
        }

        // Вызов гасится до проверки подписи: повторная и конкурентная попытки получают ChallengeUsed.
        if (!await _challenges.TryConsumeAsync(challengeId, now, cancellationToken))
        {
            return await RejectAsync(DevicesError.ChallengeUsed, challengeId, challenge.DeviceId, null, now, cancellationToken);
        }

        var device = await _devices.FindByIdAsync(challenge.DeviceId, cancellationToken);
        if (device is null)
        {
            return await RejectAsync(DevicesError.DeviceUnknown, challengeId, challenge.DeviceId, null, now, cancellationToken);
        }

        if (device.IsRevoked)
        {
            return await RejectAsync(DevicesError.DeviceRevoked, challengeId, device.Id, device.OwnerId, now, cancellationToken);
        }

        if (!_keyVerifier.Verify(device.PublicKey, DeviceSignInMessage.Build(challenge.Nonce), signature.Span))
        {
            return await RejectAsync(DevicesError.InvalidSignature, challengeId, device.Id, device.OwnerId, now, cancellationToken);
        }

        // Состояние аккаунта решается заранее через каталог Identity: отключённый и удалённый аккаунт
        // выглядят как отсутствующие. Вызывающему отдаётся общая ошибка, не раскрывающая состояние аккаунта.
        if (await _accounts.FindActiveAsync(device.OwnerId, cancellationToken) is null)
        {
            return await RejectAsync(DevicesError.DeviceUnknown, challengeId, device.Id, device.OwnerId, now, cancellationToken);
        }

        // Порт выдачи не имеет канала ошибки: если аккаунт отключили между проверкой и выдачей,
        // Identity бросает исключение, и оно превращается в ошибку домена.
        IssuedSession issued;
        try
        {
            issued = await _sessionIssuer.IssueAsync(device.OwnerId, SessionKind.Device, cancellationToken);
        }
        catch (IdentityException exception)
        {
            return await RejectAsync(
                DevicesError.DeviceUnknown, challengeId, device.Id, device.OwnerId, now, cancellationToken, exception.Error);
        }

        // Сессия запоминается за устройством до повторной проверки: отзыв устройства читает список сессий
        // после пометки отзыва, поэтому сессия либо попадёт в этот список, либо будет отозвана ниже.
        await _deviceSessions.AddAsync(device.Id, issued.SessionId, cancellationToken);
        await _devices.UpdateActivityAsync(device.Id, now, cancellationToken);

        // Устройство могли отозвать между чтением и выдачей: тогда выданная сессия отзывается сразу.
        var current = await _devices.FindByIdAsync(device.Id, cancellationToken);
        if (current is null || current.IsRevoked)
        {
            await _sessionIssuer.RevokeAsync(device.OwnerId, issued.SessionId, cancellationToken);
            return await RejectAsync(DevicesError.DeviceRevoked, challengeId, device.Id, device.OwnerId, now, cancellationToken);
        }

        await _audit.WriteAsync(
            DeviceAuditEvent.SignInSucceeded(device.Id, device.OwnerId, issued.SessionId, now),
            cancellationToken);
        return DevicesResult<DeviceSignInResult>.Ok(new DeviceSignInResult(device.Touch(now), issued));
    }

    // В аудит попадает настоящая причина без подписи и байтов вызова. Состояние устройства и аккаунта
    // вызывающему не раскрывается: для них отдаётся общая ошибка DeviceUnknown.
    private async Task<DevicesResult<DeviceSignInResult>> RejectAsync(
        DevicesError reason,
        ulong challengeId,
        DeviceId? deviceId,
        AccountId? accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken,
        IdentityError? identityError = null)
    {
        await _audit.WriteAsync(
            DeviceAuditEvent.SignInRejected(reason, now, challengeId, deviceId, accountId, identityError),
            cancellationToken);

        var hidden = reason is DevicesError.DeviceRevoked or DevicesError.DeviceUnknown;
        return DevicesResult<DeviceSignInResult>.Fail(hidden ? DevicesError.DeviceUnknown : reason);
    }
}
