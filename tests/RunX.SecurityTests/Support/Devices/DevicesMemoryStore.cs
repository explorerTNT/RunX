using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.Identity.Domain;

namespace RunX.SecurityTests.Support.Devices;

/// <summary>
/// Хранилища Devices в памяти для проверок безопасности: устройства, вызовы, учёт сессий
/// устройств и граница транзакции без реальной работы. Потокобезопасно: проверки запускают
/// сценарии параллельно.
/// </summary>
internal sealed class DevicesMemoryStore :
    IDeviceRepository,
    IDeviceChallengeStore,
    IDeviceSessionStore,
    IDeviceUnitOfWork
{
    private readonly object _gate = new();
    private readonly List<Device> _devices = [];
    private readonly Dictionary<ulong, DeviceChallenge> _challenges = [];
    private readonly List<(DeviceId DeviceId, ulong SessionId)> _deviceSessions = [];

    /// <summary>Устройства в порядке добавления.</summary>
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

    /// <summary>Число вызовов, включая погашенные.</summary>
    public int ChallengeCount
    {
        get
        {
            lock (_gate)
            {
                return _challenges.Count;
            }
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
        lock (_gate)
        {
            if (_devices.Any(existing => existing.PublicKey == device.PublicKey))
            {
                return Task.FromResult<DevicesError?>(DevicesError.KeyAlreadyUsed);
            }

            if (_devices.Any(existing => existing.Id == device.Id))
            {
                return Task.FromResult<DevicesError?>(DevicesError.ConcurrencyConflict);
            }

            if (_devices.Count(existing => existing.OwnerId == device.OwnerId && !existing.IsRevoked) >= maxDevicesPerAccount)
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
        lock (_gate)
        {
            var index = _devices.FindIndex(device => device.Id == deviceId);
            if (index >= 0)
            {
                _devices[index] = _devices[index].Touch(lastActivityAt);
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> RevokeAsync(DeviceId deviceId, DateTimeOffset revokedAt, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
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

    /// <inheritdoc />
    public Task SaveAsync(DeviceChallenge challenge, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_challenges.TryAdd(challenge.Id, challenge))
            {
                throw new InvalidOperationException("Идентификатор вызова уже занят.");
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<DeviceChallenge?> FindAsync(ulong challengeId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(_challenges.GetValueOrDefault(challengeId));
        }
    }

    /// <inheritdoc />
    public Task<bool> TryConsumeAsync(ulong challengeId, DateTimeOffset consumedAt, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_challenges.TryGetValue(challengeId, out var challenge) || challenge.IsConsumed)
            {
                return Task.FromResult(false);
            }

            _challenges[challengeId] = challenge.Consume(consumedAt);
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc />
    public Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var expired = _challenges.Values.Where(challenge => challenge.IsExpiredAt(now)).Select(challenge => challenge.Id).ToArray();
            foreach (var id in expired)
            {
                _challenges.Remove(id);
            }

            return Task.FromResult(expired.Length);
        }
    }

    /// <inheritdoc />
    public Task AddAsync(DeviceId deviceId, ulong sessionId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_deviceSessions.Contains((deviceId, sessionId)))
            {
                _deviceSessions.Add((deviceId, sessionId));
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<ulong>> ListAsync(DeviceId deviceId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<ulong>>(
                _deviceSessions.Where(entry => entry.DeviceId == deviceId).Select(entry => entry.SessionId).ToArray());
        }
    }

    /// <inheritdoc />
    public Task BeginAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task RollbackAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
