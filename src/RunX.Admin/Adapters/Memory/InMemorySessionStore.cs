using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Adapters.Memory;

/// <summary>
/// ВРЕМЕННОЕ хранилище сессий и билетов в памяти процесса, пока не готов <c>RunX.Identity</c>.
/// Значения токенов здесь не хранятся: только идентификаторы, владельцы и время. Потокобезопасно.
/// </summary>
public sealed class InMemorySessionStore : ISessionStore
{
    private readonly MemoryTable<Session> _table = new(session => session.Id);

    /// <inheritdoc />
    public Task<Session?> GetAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_table.Get(sessionId));
    }

    /// <inheritdoc />
    public Task<Page<Session>> ListAsync(SessionKind kind, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        cancellationToken.ThrowIfCancellationRequested();

        var filtered = _table.Snapshot()
            .Where(session => session.Kind == kind)
            .OrderByDescending(session => session.IssuedAt)
            .ThenBy(session => session.Id)
            .ToArray();
        var items = filtered.Skip(page.Offset).Take(page.Size).ToArray();
        return Task.FromResult(Page<Session>.Create(items, page, filtered.Length));
    }

    /// <inheritdoc />
    public Task<int> CountActiveAsync(SessionKind kind, Guid? ownerAccountId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_table.Snapshot().Count(session =>
            session.Kind == kind
            && !session.IsRevoked
            && (ownerAccountId is null || session.OwnerAccountId == ownerAccountId)));
    }

    /// <inheritdoc />
    public Task<(int Sessions, int Tickets)> RevokeAllForOwnerAsync(
        Guid ownerAccountId,
        DateTimeOffset revokedAt,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sessions = 0;
        var tickets = 0;
        foreach (var session in _table.Snapshot())
        {
            if (session.IsRevoked || session.OwnerAccountId != ownerAccountId)
            {
                continue;
            }

            _table.Upsert(session.WithRevoked(revokedAt));
            if (session.Kind == SessionKind.Ticket)
            {
                tickets++;
            }
            else
            {
                sessions++;
            }
        }

        return Task.FromResult((sessions, tickets));
    }

    /// <inheritdoc />
    public Task UpsertAsync(Session session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        cancellationToken.ThrowIfCancellationRequested();
        _table.Upsert(session);
        return Task.CompletedTask;
    }
}
