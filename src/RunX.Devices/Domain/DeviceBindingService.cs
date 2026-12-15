using RunX.Devices.Ports;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.Devices.Domain;

/// <summary>
/// Сценарий привязки устройства к аккаунту. Требует действующей сессии входа по паролю:
/// сессия устройства не позволяет привязывать другие устройства. Ключ уникален во всей
/// системе, отозванное устройство ключ не освобождает. Устройство не больше лимита на
/// аккаунт, запись и проверка лимита проходят одной транзакцией.
/// </summary>
public sealed class DeviceBindingService
{
    /// <summary>Попыток получить свободный случайный идентификатор устройства.</summary>
    private const int MaxIdentifierAttempts = 8;

    private readonly IDeviceRepository _devices;
    private readonly IDeviceUnitOfWork _unitOfWork;
    private readonly IDeviceSessionDirectory _sessionDirectory;
    private readonly IDeviceKeyVerifier _keyVerifier;
    private readonly ISecretGenerator _secrets;
    private readonly IIdentityClock _clock;
    private readonly IDeviceAudit _audit;
    private readonly DevicesOptions _options;

    /// <summary>Создаёт сценарий привязки.</summary>
    public DeviceBindingService(
        IDeviceRepository devices,
        IDeviceUnitOfWork unitOfWork,
        IDeviceSessionDirectory sessionDirectory,
        IDeviceKeyVerifier keyVerifier,
        ISecretGenerator secrets,
        IIdentityClock clock,
        IDeviceAudit audit,
        DevicesOptions options)
    {
        ArgumentNullException.ThrowIfNull(devices);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionDirectory);
        ArgumentNullException.ThrowIfNull(keyVerifier);
        ArgumentNullException.ThrowIfNull(secrets);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentNullException.ThrowIfNull(options);
        options.EnsureValid();

        _devices = devices;
        _unitOfWork = unitOfWork;
        _sessionDirectory = sessionDirectory;
        _keyVerifier = keyVerifier;
        _secrets = secrets;
        _clock = clock;
        _audit = audit;
        _options = options;
    }

    /// <summary>
    /// Привязывает устройство с открытым ключом к аккаунту и возвращает созданное устройство.
    /// Сессия задаётся идентификатором, полученным при проверке токена доступа.
    /// </summary>
    /// <remarks>
    /// Ошибки: <see cref="DevicesError.SessionRequired"/>, <see cref="DevicesError.LabelTooLong"/>,
    /// <see cref="DevicesError.InvalidPublicKey"/>, <see cref="DevicesError.KeyAlreadyUsed"/>,
    /// <see cref="DevicesError.DeviceLimitReached"/>, <see cref="DevicesError.ConcurrencyConflict"/>.
    /// </remarks>
    public async Task<DevicesResult<Device>> BindAsync(
        AccountId accountId,
        ulong sessionId,
        ReadOnlyMemory<byte> publicKeySpki,
        string? label,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = _clock.UtcNow;

        // Привязка только из действующей сессии входа по паролю: неизвестная, чужая, отозванная
        // и сессия устройства дают одну ошибку, чтобы не раскрывать состояние чужих сессий.
        var session = sessionId == 0
            ? null
            : await _sessionDirectory.FindActiveAsync(accountId, sessionId, cancellationToken);
        if (session is null || session.Kind != SessionKind.User)
        {
            return await RejectAsync(accountId, DevicesError.SessionRequired, now, cancellationToken);
        }

        if (!DeviceLabel.TryCreate(label, out var deviceLabel))
        {
            return await RejectAsync(accountId, DevicesError.LabelTooLong, now, cancellationToken);
        }

        // Ключ проверяет адаптер: домен хранит байты и его заключение.
        var check = _keyVerifier.Check(publicKeySpki);
        if (check != DeviceKeyCheck.EcdsaP256)
        {
            return await RejectAsync(accountId, DevicesError.InvalidPublicKey, now, cancellationToken);
        }

        var key = DevicePublicKey.FromSpki(publicKeySpki, check);

        // Предварительная проверка экономит транзакцию; гонку закрывает хранилище в TryAddAsync.
        // Отозванное устройство ключ не освобождает: тот же ключ повторно не привязывается.
        if (await _devices.FindByKeyAsync(key.Spki, cancellationToken) is not null)
        {
            return await RejectAsync(accountId, DevicesError.KeyAlreadyUsed, now, cancellationToken);
        }

        var id = await AllocateDeviceIdAsync(cancellationToken);
        var device = Device.Create(id, accountId, key, deviceLabel, now);

        // Устройство записывается вместе с проверкой лимита одной транзакцией: либо обе проверки и запись, либо ничего.
        var result = await _unitOfWork.ExecuteAsync(
            async token =>
            {
                var failure = await _devices.TryAddAsync(device, _options.MaxDevicesPerAccount, token);
                return failure is { } code ? DevicesResult<Device>.Fail(code) : DevicesResult<Device>.Ok(device);
            },
            cancellationToken);
        if (result.IsError)
        {
            return await RejectAsync(accountId, result.Error!.Value, now, cancellationToken);
        }

        await _audit.WriteAsync(DeviceAuditEvent.DeviceBound(device.Id, accountId, now), cancellationToken);
        return result;
    }

    // Отказ попадает в аудит без ключа и метки: только аккаунт и причина.
    private async Task<DevicesResult<Device>> RejectAsync(
        AccountId accountId,
        DevicesError error,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await _audit.WriteAsync(DeviceAuditEvent.BindingRejected(accountId, error, now), cancellationToken);
        return DevicesResult<Device>.Fail(error);
    }

    // Идентификатор случаен: свободный берётся с первой попытки почти всегда, проверка закрывает коллизию.
    private async Task<DeviceId> AllocateDeviceIdAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxIdentifierAttempts; attempt++)
        {
            var id = new DeviceId(_secrets.NextUInt64());
            if (!id.IsNone && await _devices.FindByIdAsync(id, cancellationToken) is null)
            {
                return id;
            }
        }

        throw new InvalidOperationException("Генератор не выдал свободный идентификатор устройства.");
    }
}
