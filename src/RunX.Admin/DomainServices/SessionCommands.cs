using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.DomainServices;

/// <summary>
/// Действия администратора над сессиями и билетами: списки и отзыв с записью в аудит.
/// Вид отзыва определяет по самой записи, поэтому в аудит попадает точное действие.
/// </summary>
public sealed class SessionCommands(ISessionStore sessions, IAuditLog audit, IAdminClock clock) : ISessionCommands
{
    /// <inheritdoc />
    public Task<Page<Session>> ListAsync(SessionKind kind, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        return sessions.ListAsync(kind, page, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CommandResult> RevokeAsync(Guid sessionId, AdminActor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        var session = await sessions.GetAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return CommandResult.NotFound();
        }

        if (session.IsRevoked)
        {
            return CommandResult.InvalidState(session.Kind == SessionKind.Ticket
                ? "Билет уже отозван."
                : "Сессия уже отозвана.");
        }

        var now = clock.UtcNow;
        await sessions.UpsertAsync(session.WithRevoked(now), cancellationToken);
        var isTicket = session.Kind == SessionKind.Ticket;
        await audit.RecordAsync(
            AuditEntry.Pending(
                now,
                actor,
                isTicket ? AdminActions.RevokeTicket : AdminActions.RevokeSession,
                isTicket ? AuditTarget.Ticket : AuditTarget.Session,
                sessionId.ToString("D"),
                $"Владелец: {session.OwnerAccountId:D}."),
            cancellationToken);
        return CommandResult.Applied();
    }
}
