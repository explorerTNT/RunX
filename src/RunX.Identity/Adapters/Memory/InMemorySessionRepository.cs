using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.Identity.Adapters.Memory;

/// <summary>
/// Сессии в памяти процесса. Временная реализация на время, пока в RunX.Infrastructure
/// нет хранилища на PostgreSQL. Хранится хеш токена доступа, сам токен сюда не попадает.
/// Число сессий ограничено: при переполнении сначала удаляются истёкшие, затем самые
/// давно активные. Потокобезопасно.
/// </summary>
public sealed class InMemorySessionRepository : ISessionRepository
{
    /// <summary>Наибольшее число сессий в памяти.</summary>
    public const int MaxSessions = 100_000;

    private readonly TimeProvider _clock;
    private readonly object _gate = new();
    private readonly Dictionary<ulong, Session> _sessions = [];
    private readonly Dictionary<string, ulong> _tokenHashes = new(StringComparer.Ordinal);

    /// <summary>Создаёт пустое хранилище с часами для поиска истёкших сессий.</summary>
    public InMemorySessionRepository(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <summary>Число сессий в памяти.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _sessions.Count;
            }
        }
    }

    /// <inheritdoc />
    public Task AddAsync(Session session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_sessions.ContainsKey(session.Id) || _tokenHashes.ContainsKey(session.TokenHash))
            {
                throw new InvalidOperationException("Идентификатор или хеш токена сессии уже занят.");
            }

            _sessions.Add(session.Id, session);
            _tokenHashes.Add(session.TokenHash, session.Id);
            Trim(_clock.GetUtcNow());
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<Session?> FindByIdAsync(ulong sessionId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_sessions.GetValueOrDefault(sessionId));
        }
    }

    /// <inheritdoc />
    public Task<Session?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(
                _tokenHashes.TryGetValue(tokenHash, out var id) && _sessions.TryGetValue(id, out var session) ? session : null);
        }
    }

    /// <inheritdoc />
    public Task UpdateActivityAsync(ulong sessionId, DateTimeOffset lastActivityAt, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_sessions.TryGetValue(sessionId, out var session))
            {
                _sessions[sessionId] = session.Touch(lastActivityAt);
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> RevokeAsync(ulong sessionId, DateTimeOffset revokedAt, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (!_sessions.TryGetValue(sessionId, out var session) || session.IsRevoked)
            {
                return Task.FromResult(false);
            }

            _sessions[sessionId] = session.Revoke(revokedAt);
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc />
    public Task<int> RevokeAllAsync(AccountId accountId, DateTimeOffset revokedAt, CancellationToken cancellationToken) =>
        RevokeWhereAsync(session => session.AccountId == accountId, revokedAt, cancellationToken);

    /// <inheritdoc />
    public Task<int> RevokeAllExceptAsync(AccountId accountId, ulong keptSessionId, DateTimeOffset revokedAt, CancellationToken cancellationToken) =>
        RevokeWhereAsync(session => session.AccountId == accountId && session.Id != keptSessionId, revokedAt, cancellationToken);

    /// <inheritdoc />
    public Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(RemoveWhere(session => session.IsExpiredAt(now)));
        }
    }

    private Task<int> RevokeWhereAsync(Func<Session, bool> predicate, DateTimeOffset revokedAt, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var count = 0;
            foreach (var id in _sessions.Keys.ToList())
            {
                var session = _sessions[id];
                if (!session.IsRevoked && predicate(session))
                {
                    _sessions[id] = session.Revoke(revokedAt);
                    count++;
                }
            }

            return Task.FromResult(count);
        }
    }

    // Предел памяти: сначала уходят истёкшие, затем самые давно активные сессии.
    private void Trim(DateTimeOffset now)
    {
        if (_sessions.Count <= MaxSessions)
        {
            return;
        }

        RemoveWhere(session => session.IsExpiredAt(now));
        while (_sessions.Count > MaxSessions)
        {
            var oldest = _sessions.Values.MinBy(session => session.LastActivityAt)!;
            Remove(oldest);
        }
    }

    private int RemoveWhere(Func<Session, bool> predicate)
    {
        var removed = _sessions.Values.Where(predicate).ToList();
        foreach (var session in removed)
        {
            Remove(session);
        }

        return removed.Count;
    }

    private void Remove(Session session)
    {
        _sessions.Remove(session.Id);
        _tokenHashes.Remove(session.TokenHash);
    }
}
