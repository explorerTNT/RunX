using RunX.Identity.Ports;

namespace RunX.Identity.Domain;

/// <summary>
/// Сценарий проверки токена доступа: по хешу токена находится сессия. Сессия действительна,
/// если она не отозвана, не истекла и аккаунт активен. Время последней активности обновляется
/// не чаще заданного интервала. Каждый отказ попадает в аудит без самого токена.
/// </summary>
public sealed class AccessTokenValidator
{
    private readonly IAccountRepository _accounts;
    private readonly ISessionRepository _sessions;
    private readonly ITokenHasher _tokenHasher;
    private readonly IIdentityAudit _audit;
    private readonly IIdentityClock _clock;
    private readonly TimeSpan _activityUpdateInterval;

    /// <summary>Создаёт проверку токена.</summary>
    public AccessTokenValidator(
        IAccountRepository accounts,
        ISessionRepository sessions,
        ITokenHasher tokenHasher,
        IIdentityAudit audit,
        IIdentityClock clock,
        TimeSpan activityUpdateInterval)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(tokenHasher);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentNullException.ThrowIfNull(clock);
        if (activityUpdateInterval < TimeSpan.Zero)
        {
            throw new ArgumentException("Интервал обновления активности не может быть отрицательным.", nameof(activityUpdateInterval));
        }

        _accounts = accounts;
        _sessions = sessions;
        _tokenHasher = tokenHasher;
        _audit = audit;
        _clock = clock;
        _activityUpdateInterval = activityUpdateInterval;
    }

    /// <summary>
    /// Проверяет строку токена, как её прислал клиент. Строка не в формате токена даёт
    /// <see cref="IdentityError.SessionUnknown"/>.
    /// </summary>
    public async Task<IdentityResult<ValidatedSession>> ValidateAsync(string tokenValue, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = _clock.UtcNow;
        if (!AccessToken.TryParse(tokenValue, out var token))
        {
            return await RejectAsync(IdentityError.SessionUnknown, null, now, cancellationToken);
        }

        return await ValidateCoreAsync(token, now, cancellationToken);
    }

    /// <summary>Проверяет разобранный токен.</summary>
    public async Task<IdentityResult<ValidatedSession>> ValidateAsync(AccessToken token, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(token);
        cancellationToken.ThrowIfCancellationRequested();
        return await ValidateCoreAsync(token, _clock.UtcNow, cancellationToken);
    }

    // Проверки идут по порядку, на первой не прошедшей возвращается отказ.
    private async Task<IdentityResult<ValidatedSession>> ValidateCoreAsync(
        AccessToken token,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var tokenHash = await _tokenHasher.HashAsync(token, cancellationToken);
        var session = await _sessions.FindByTokenHashAsync(tokenHash, cancellationToken);
        if (session is null)
        {
            return await RejectAsync(IdentityError.SessionUnknown, null, now, cancellationToken);
        }

        if (session.IsRevoked)
        {
            return await RejectAsync(IdentityError.SessionRevoked, session.Id, now, cancellationToken);
        }

        if (session.IsExpiredAt(now))
        {
            return await RejectAsync(IdentityError.SessionExpired, session.Id, now, cancellationToken);
        }

        var account = await _accounts.FindByIdAsync(session.AccountId, cancellationToken);
        if (account is null || account.Status == AccountStatus.Deleted)
        {
            return await RejectAsync(IdentityError.AccountDeleted, session.Id, now, cancellationToken);
        }

        if (account.Status == AccountStatus.Disabled)
        {
            return await RejectAsync(IdentityError.AccountDisabled, session.Id, now, cancellationToken);
        }

        // Запись в хранилище не чаще заданного интервала: частые проверки не создают нагрузки.
        if (now - session.LastActivityAt >= _activityUpdateInterval)
        {
            await _sessions.UpdateActivityAsync(session.Id, now, cancellationToken);
            session = session.Touch(now);
        }

        return IdentityResult<ValidatedSession>.Ok(new ValidatedSession(account, session));
    }

    // Отказ попадает в аудит: только причина и, если сессия найдена, её идентификатор.
    private async Task<IdentityResult<ValidatedSession>> RejectAsync(
        IdentityError error,
        ulong? sessionId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await _audit.WriteAsync(IdentityAuditEvent.TokenRejected(error, now, sessionId), cancellationToken);
        return IdentityResult<ValidatedSession>.Fail(error);
    }
}
