using RunX.Identity.Ports;

namespace RunX.Identity.Domain;

/// <summary>
/// Сценарий отзыва: одна сессия по идентификатору или все сессии аккаунта. После отзыва
/// токен сессии перестаёт проходить проверку.
/// </summary>
public sealed class SessionRevocationService
{
    private readonly ISessionRepository _sessions;
    private readonly IIdentityAudit _audit;
    private readonly IIdentityClock _clock;

    /// <summary>Создаёт сценарий отзыва.</summary>
    public SessionRevocationService(ISessionRepository sessions, IIdentityAudit audit, IIdentityClock clock)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentNullException.ThrowIfNull(clock);

        _sessions = sessions;
        _audit = audit;
        _clock = clock;
    }

    /// <summary>
    /// Отзывает сессию аккаунта по идентификатору. Чужая и неизвестная сессии дают одну ошибку
    /// <see cref="IdentityError.SessionUnknown"/>, повторный отзыв даёт <see cref="IdentityError.SessionRevoked"/>.
    /// </summary>
    public async Task<IdentityResult> RevokeAsync(AccountId accountId, ulong sessionId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = _clock.UtcNow;
        var session = await _sessions.FindByIdAsync(sessionId, cancellationToken);

        // Вызывающему нельзя узнать, существует ли чужая сессия.
        if (session is null || session.AccountId != accountId)
        {
            return await RejectAsync(accountId, sessionId, IdentityError.SessionUnknown, now, cancellationToken);
        }

        // RevokeAsync возвращает false, если сессию отозвали конкурентно между чтением и отзывом.
        if (session.IsRevoked || !await _sessions.RevokeAsync(sessionId, now, cancellationToken))
        {
            return await RejectAsync(accountId, sessionId, IdentityError.SessionRevoked, now, cancellationToken);
        }

        await _audit.WriteAsync(IdentityAuditEvent.SessionRevoked(accountId, sessionId, now), cancellationToken);
        return IdentityResult.Ok();
    }

    /// <summary>Отзывает все действующие сессии аккаунта.</summary>
    public async Task<IdentityResult> RevokeAllAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = _clock.UtcNow;
        var count = await _sessions.RevokeAllAsync(accountId, now, cancellationToken);
        await _audit.WriteAsync(IdentityAuditEvent.SessionsRevoked(accountId, count, now), cancellationToken);
        return IdentityResult.Ok();
    }

    private async Task<IdentityResult> RejectAsync(
        AccountId accountId,
        ulong sessionId,
        IdentityError error,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await _audit.WriteAsync(IdentityAuditEvent.SessionRevoked(accountId, sessionId, now, error), cancellationToken);
        return IdentityResult.Fail(error);
    }
}
