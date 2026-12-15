using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.UnitTests.Support.Identity;

/// <summary>
/// Хранилище сессий в памяти: добавление, поиск по идентификатору и хешу токена,
/// обновление активности, отзыв и удаление истёкших.
/// </summary>
internal sealed class MemorySessionRepository : ISessionRepository
{
    private readonly MemoryUnitOfWork? _log;
    private readonly List<Session> _sessions = [];

    /// <summary>Создаёт пустое хранилище. <paramref name="log"/> получает записи об операциях.</summary>
    public MemorySessionRepository(MemoryUnitOfWork? log = null)
    {
        _log = log;
    }

    /// <summary>Сохранённые сессии.</summary>
    public IReadOnlyList<Session> Sessions => _sessions;

    /// <inheritdoc />
    public Task AddAsync(Session session, CancellationToken cancellationToken)
    {
        _log?.Record("sessions.add");
        if (_sessions.Any(existing => existing.Id == session.Id))
        {
            throw new InvalidOperationException("Идентификатор сессии уже занят.");
        }

        _sessions.Add(session);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<Session?> FindByIdAsync(ulong sessionId, CancellationToken cancellationToken) =>
        Task.FromResult(_sessions.FirstOrDefault(session => session.Id == sessionId));

    /// <inheritdoc />
    public Task<Session?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        Task.FromResult(_sessions.FirstOrDefault(session => session.TokenHash == tokenHash));

    /// <inheritdoc />
    public Task UpdateActivityAsync(ulong sessionId, DateTimeOffset lastActivityAt, CancellationToken cancellationToken)
    {
        _log?.Record("sessions.updateActivity");
        var index = _sessions.FindIndex(session => session.Id == sessionId);
        if (index >= 0)
        {
            _sessions[index] = _sessions[index].Touch(lastActivityAt);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> RevokeAsync(ulong sessionId, DateTimeOffset revokedAt, CancellationToken cancellationToken)
    {
        _log?.Record("sessions.revoke");
        var index = _sessions.FindIndex(session => session.Id == sessionId);
        if (index < 0 || _sessions[index].IsRevoked)
        {
            return Task.FromResult(false);
        }

        _sessions[index] = _sessions[index].Revoke(revokedAt);
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task<int> RevokeAllAsync(AccountId accountId, DateTimeOffset revokedAt, CancellationToken cancellationToken) =>
        Task.FromResult(RevokeWhere(session => session.AccountId == accountId, revokedAt, "sessions.revokeAll"));

    /// <inheritdoc />
    public Task<int> RevokeAllExceptAsync(AccountId accountId, ulong keptSessionId, DateTimeOffset revokedAt, CancellationToken cancellationToken) =>
        Task.FromResult(RevokeWhere(
            session => session.AccountId == accountId && session.Id != keptSessionId,
            revokedAt,
            "sessions.revokeAllExcept"));

    /// <inheritdoc />
    public Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        _log?.Record("sessions.deleteExpired");
        var expired = _sessions.Where(session => session.IsExpiredAt(now)).ToList();
        foreach (var session in expired)
        {
            _sessions.Remove(session);
        }

        return Task.FromResult(expired.Count);
    }

    private int RevokeWhere(Func<Session, bool> predicate, DateTimeOffset revokedAt, string operation)
    {
        _log?.Record(operation);
        var count = 0;
        for (var index = 0; index < _sessions.Count; index++)
        {
            if (!_sessions[index].IsRevoked && predicate(_sessions[index]))
            {
                _sessions[index] = _sessions[index].Revoke(revokedAt);
                count++;
            }
        }

        return count;
    }
}
