using RunX.ConsoleServices.Domain;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Вызовы dauth в памяти процесса. Вызовы живут одну минуту, поэтому хранятся в порядке
/// выдачи: истёкшие удаляются с головы очереди при каждом сохранении и поиске. Число вызовов
/// ограничено, чтобы поток запросов не занял всю память. Потокобезопасно.
/// </summary>
public sealed class InMemoryDauthChallengeStore : IDauthChallengeStore
{
    /// <summary>Наибольшее число вызовов в памяти. При превышении самые старые вытесняются.</summary>
    public const int MaxChallenges = 10_000;

    private readonly object _gate = new();
    private readonly TimeProvider _clock;
    private readonly Dictionary<string, DauthChallenge> _challenges = new(StringComparer.Ordinal);
    private readonly Queue<string> _order = new();

    /// <summary>Создаёт пустое хранилище.</summary>
    public InMemoryDauthChallengeStore(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <summary>Число вызовов в памяти.</summary>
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
    public Task SaveAsync(DauthChallenge challenge, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(challenge);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            RemoveExpired(_clock.GetUtcNow());
            if (_challenges.TryAdd(challenge.Encoded, challenge))
            {
                _order.Enqueue(challenge.Encoded);
            }

            while (_challenges.Count > MaxChallenges)
            {
                _challenges.Remove(_order.Dequeue());
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<DauthChallenge?> FindAsync(string encodedChallenge, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(encodedChallenge);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (_challenges.TryGetValue(encodedChallenge, out var challenge) && !challenge.IsExpiredAt(_clock.GetUtcNow()))
            {
                return Task.FromResult<DauthChallenge?>(challenge);
            }
        }

        return Task.FromResult<DauthChallenge?>(null);
    }

    // Срок у всех вызовов одинаковый, поэтому очередь идёт в порядке истечения.
    private void RemoveExpired(DateTimeOffset now)
    {
        while (_order.TryPeek(out var oldest))
        {
            if (_challenges.TryGetValue(oldest, out var challenge) && !challenge.IsExpiredAt(now))
            {
                break;
            }

            _order.Dequeue();
            _challenges.Remove(oldest);
        }
    }
}
