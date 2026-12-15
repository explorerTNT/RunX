using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.Identity.Domain;

namespace RunX.UnitTests.Support.Devices;

/// <summary>
/// Хранилище устройств в памяти: поиск по идентификатору и ключу, добавление с проверкой
/// уникальности ключа и лимита, обновление активности и отзыв. Потокобезопасно.
/// </summary>
internal sealed class MemoryDeviceRepository : IDeviceRepository
{
    private readonly object _gate = new();
    private readonly MemoryDeviceUnitOfWork? _log;
    private readonly List<Device> _devices = [];

    /// <summary>Создаёт пустое хранилище. <paramref name="log"/> получает записи об операциях.</summary>
    public MemoryDeviceRepository(MemoryDeviceUnitOfWork? log = null)
    {
        _log = log;
    }

    /// <summary>true, если <see cref="TryAddAsync"/> требует открытой транзакции (запись с проверкой лимита одной транзакцией).</summary>
    public bool RequireTransaction { get; set; } = true;

    /// <summary>Если задано, следующий вызов <see cref="TryAddAsync"/> возвращает эту ошибку (имитация гонки двух привязок).</summary>
    public DevicesError? ForceAddFailure { get; set; }

    /// <summary>true, если следующий вызов <see cref="RevokeAsync"/> должен вернуть false (имитация конкурентного отзыва).</summary>
    public bool RejectNextRevoke { get; set; }

    /// <summary>Вызывается после обновления активности: имитирует действие, произошедшее конкурентно.</summary>
    public Action? AfterUpdateActivity { get; set; }

    /// <summary>Сохранённые устройства в порядке добавления.</summary>
    public IReadOnlyList<Device> Devices
    {
        get
        {
            lock (_gate)
            {
                return _devices.ToArray();
            }
        }
    }

    /// <summary>Блокировка хранилища: помогает имитировать конкурентные операции.</summary>
    public object Gate => _gate;

    /// <summary>Удаляет устройство напрямую: имитирует исчезновение записи до входа по вызову.</summary>
    public void Remove(DeviceId deviceId)
    {
        lock (_gate)
        {
            _devices.RemoveAll(device => device.Id == deviceId);
        }
    }

    /// <inheritdoc />
    public Task<Device?> FindByIdAsync(DeviceId deviceId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(_devices.FirstOrDefault(device => device.Id == deviceId));
        }
    }

    /// <inheritdoc />
    public Task<Device?> FindByKeyAsync(ReadOnlyMemory<byte> publicKeySpki, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(_devices.FirstOrDefault(device => device.PublicKey.Spki.Span.SequenceEqual(publicKeySpki.Span)));
        }
    }

    /// <inheritdoc />
    public Task<DevicesError?> TryAddAsync(Device device, int maxDevicesPerAccount, CancellationToken cancellationToken)
    {
        _log?.Record("devices.add");
        if (RequireTransaction && _log is { IsOpen: false })
        {
            throw new InvalidOperationException("Устройство записано вне транзакции.");
        }

        lock (_gate)
        {
            if (ForceAddFailure is { } forced)
            {
                ForceAddFailure = null;
                return Task.FromResult<DevicesError?>(forced);
            }

            // Ключ уникален навсегда: отозванное устройство ключ не освобождает.
            if (_devices.Any(existing => existing.PublicKey == device.PublicKey))
            {
                return Task.FromResult<DevicesError?>(DevicesError.KeyAlreadyUsed);
            }

            if (_devices.Any(existing => existing.Id == device.Id))
            {
                return Task.FromResult<DevicesError?>(DevicesError.ConcurrencyConflict);
            }

            var active = _devices.Count(existing => existing.OwnerId == device.OwnerId && !existing.IsRevoked);
            if (active >= maxDevicesPerAccount)
            {
                return Task.FromResult<DevicesError?>(DevicesError.DeviceLimitReached);
            }

            _devices.Add(device);
            return Task.FromResult<DevicesError?>(null);
        }
    }

    /// <inheritdoc />
    public Task UpdateActivityAsync(DeviceId deviceId, DateTimeOffset lastActivityAt, CancellationToken cancellationToken)
    {
        _log?.Record("devices.updateActivity");
        lock (_gate)
        {
            var index = _devices.FindIndex(device => device.Id == deviceId);
            if (index >= 0)
            {
                // Обновление активности никогда не отменяет отзыв.
                _devices[index] = _devices[index].Touch(lastActivityAt);
            }
        }

        AfterUpdateActivity?.Invoke();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> RevokeAsync(DeviceId deviceId, DateTimeOffset revokedAt, CancellationToken cancellationToken)
    {
        _log?.Record("devices.revoke");
        lock (_gate)
        {
            if (RejectNextRevoke)
            {
                RejectNextRevoke = false;
                return Task.FromResult(false);
            }

            var index = _devices.FindIndex(device => device.Id == deviceId);
            if (index < 0 || _devices[index].IsRevoked)
            {
                return Task.FromResult(false);
            }

            _devices[index] = _devices[index].Revoke(revokedAt);
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<Device>> ListByOwnerAsync(AccountId ownerId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<Device>>(_devices.Where(device => device.OwnerId == ownerId).ToArray());
        }
    }
}
