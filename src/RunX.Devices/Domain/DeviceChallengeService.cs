using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.Identity.Ports;

namespace RunX.Devices.Domain;

/// <summary>
/// Сценарий выдачи вызова на вход по ключу. По открытому ключу находится действующее
/// устройство, ему выдаётся одноразовый вызов сроком из настроек (по документу 2 минуты).
/// Неизвестный и отозванный ключ дают вызывающему одну ошибку: выдать вызов нечем, а по
/// ответу нельзя узнать, существует ли устройство. Настоящая причина пишется в аудит.
/// </summary>
public sealed class DeviceChallengeService
{
    /// <summary>Попыток получить свободный случайный идентификатор вызова.</summary>
    private const int MaxIdentifierAttempts = 8;

    private readonly IDeviceRepository _devices;
    private readonly IDeviceChallengeStore _challenges;
    private readonly IDeviceKeyVerifier _keyVerifier;
    private readonly ISecretGenerator _secrets;
    private readonly IIdentityClock _clock;
    private readonly IDeviceAudit _audit;
    private readonly DevicesOptions _options;

    /// <summary>Создаёт сценарий выдачи вызова.</summary>
    public DeviceChallengeService(
        IDeviceRepository devices,
        IDeviceChallengeStore challenges,
        IDeviceKeyVerifier keyVerifier,
        ISecretGenerator secrets,
        IIdentityClock clock,
        IDeviceAudit audit,
        DevicesOptions options)
    {
        ArgumentNullException.ThrowIfNull(devices);
        ArgumentNullException.ThrowIfNull(challenges);
        ArgumentNullException.ThrowIfNull(keyVerifier);
        ArgumentNullException.ThrowIfNull(secrets);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentNullException.ThrowIfNull(options);
        options.EnsureValid();

        _devices = devices;
        _challenges = challenges;
        _keyVerifier = keyVerifier;
        _secrets = secrets;
        _clock = clock;
        _audit = audit;
        _options = options;
    }

    /// <summary>Выдаёт вызов действующему устройству с заданным открытым ключом.</summary>
    /// <remarks>
    /// Ошибки: <see cref="DevicesError.DeviceUnknown"/> (устройство неизвестно или отозвано).
    /// </remarks>
    public async Task<DevicesResult<DeviceChallenge>> CreateAsync(
        ReadOnlyMemory<byte> publicKeySpki,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = _clock.UtcNow;

        // Ключ, который не прошёл разбор, не ищется: устройство с таким ключом не существует.
        // Хранилище ищет по байтам, а запись у устройств каноническая.
        var device = _keyVerifier.Check(publicKeySpki) == DeviceKeyCheck.EcdsaP256
            ? await _devices.FindByKeyAsync(publicKeySpki, cancellationToken)
            : null;
        if (device is null)
        {
            return await RejectAsync(DevicesError.DeviceUnknown, null, now, cancellationToken);
        }

        if (device.IsRevoked)
        {
            return await RejectAsync(DevicesError.DeviceRevoked, device, now, cancellationToken);
        }

        var challenge = new DeviceChallenge(
            await AllocateChallengeIdAsync(cancellationToken),
            device.Id,
            _secrets.NextBytes(DeviceChallenge.NonceSize),
            now + _options.ChallengeLifetime,
            null);
        await _challenges.SaveAsync(challenge, cancellationToken);

        await _audit.WriteAsync(
            DeviceAuditEvent.ChallengeIssued(device.Id, device.OwnerId, challenge.Id, now),
            cancellationToken);
        return DevicesResult<DeviceChallenge>.Ok(challenge);
    }

    // Вызывающему отдаётся общая ошибка, в аудит пишется настоящая причина. Ключ в аудит не попадает.
    private async Task<DevicesResult<DeviceChallenge>> RejectAsync(
        DevicesError reason,
        Device? device,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await _audit.WriteAsync(
            DeviceAuditEvent.ChallengeRejected(reason, now, device?.Id, device?.OwnerId),
            cancellationToken);
        return DevicesResult<DeviceChallenge>.Fail(DevicesError.DeviceUnknown);
    }

    // Идентификатор случаен: свободный берётся с первой попытки почти всегда, проверка закрывает коллизию.
    private async Task<ulong> AllocateChallengeIdAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxIdentifierAttempts; attempt++)
        {
            var id = _secrets.NextUInt64();
            if (id != 0 && await _challenges.FindAsync(id, cancellationToken) is null)
            {
                return id;
            }
        }

        throw new InvalidOperationException("Генератор не выдал свободный идентификатор вызова.");
    }
}
