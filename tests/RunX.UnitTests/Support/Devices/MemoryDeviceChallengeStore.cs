using RunX.Devices.Domain;
using RunX.Devices.Ports;

namespace RunX.UnitTests.Support.Devices;

/// <summary>
/// Хранилище вызовов в памяти: сохранение, чтение, атомарное погашение и удаление
/// истёкших. Погашенный вызов остаётся в хранилище до удаления истёкших. Потокобезопасно.
/// </summary>
internal sealed class MemoryDeviceChallengeStore : IDeviceChallengeStore
{
    private readonly object _gate = new();
    private readonly MemoryDeviceUnitOfWork? _log;
    private readonly Dictionary<ulong, DeviceChallenge> _challenges = [];

    /// <summary>Создаёт пустое хранилище. <paramref name="log"/> получает записи об операциях.</summary>
    public MemoryDeviceChallengeStore(MemoryDeviceUnitOfWork? log = null)
    {
        _log = log;
    }

    /// <summary>Число вызовов в хранилище, включая погашенные.</summary>
    public int Count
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
    public Task SaveAsync(DeviceChallenge challenge, CancellationToken cancellationToken)
    {
        _log?.Record("challenges.save");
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
        _log?.Record("challenges.consume");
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
        _log?.Record("challenges.deleteExpired");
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
}
