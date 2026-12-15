using RunX.Identity.Ports;

namespace RunX.Identity.Domain;

/// <summary>
/// Сценарий смены пароля: требуется текущий пароль. Хеш заменяется, версия аккаунта
/// увеличивается, остальные сессии аккаунта отзываются. Запись проходит одной транзакцией.
/// </summary>
public sealed class PasswordChangeService
{
    private readonly IAccountRepository _accounts;
    private readonly IPasswordRepository _passwords;
    private readonly ISessionRepository _sessions;
    private readonly IPasswordHasher _hasher;
    private readonly IIdentityClock _clock;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdentityAudit _audit;

    /// <summary>Создаёт сценарий смены пароля.</summary>
    public PasswordChangeService(
        IAccountRepository accounts,
        IPasswordRepository passwords,
        ISessionRepository sessions,
        IPasswordHasher hasher,
        IIdentityClock clock,
        IIdentityUnitOfWork unitOfWork,
        IIdentityAudit audit)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(passwords);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(hasher);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(audit);

        _accounts = accounts;
        _passwords = passwords;
        _sessions = sessions;
        _hasher = hasher;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _audit = audit;
    }

    /// <summary>Меняет пароль и отзывает все сессии аккаунта.</summary>
    public Task<IdentityResult> ChangeAsync(
        AccountId accountId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken) =>
        ChangeAsync(accountId, keptSessionId: 0, currentPassword, newPassword, cancellationToken);

    /// <summary>
    /// Меняет пароль и отзывает все сессии аккаунта, кроме <paramref name="keptSessionId"/>:
    /// сессия, из которой пришёл запрос, остаётся действующей. Ноль отзывает все сессии.
    /// </summary>
    /// <remarks>
    /// Ошибки: <see cref="IdentityError.AccountDeleted"/>, <see cref="IdentityError.AccountDisabled"/>,
    /// <see cref="IdentityError.PasswordMismatch"/>, <see cref="IdentityError.WeakPassword"/>,
    /// <see cref="IdentityError.ConcurrencyConflict"/>.
    /// </remarks>
    public async Task<IdentityResult> ChangeAsync(
        AccountId accountId,
        ulong keptSessionId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(currentPassword);
        ArgumentNullException.ThrowIfNull(newPassword);
        cancellationToken.ThrowIfCancellationRequested();
        var now = _clock.UtcNow;

        var account = await _accounts.FindByIdAsync(accountId, cancellationToken);
        if (account is null || account.Status == AccountStatus.Deleted)
        {
            return await FailAsync(accountId, IdentityError.AccountDeleted, now, cancellationToken);
        }

        if (account.Status == AccountStatus.Disabled)
        {
            return await FailAsync(accountId, IdentityError.AccountDisabled, now, cancellationToken);
        }

        var credential = await _passwords.FindByAccountIdAsync(accountId, cancellationToken);
        if (credential is null || !await _hasher.VerifyAsync(currentPassword, credential.Hash, cancellationToken))
        {
            return await FailAsync(accountId, IdentityError.PasswordMismatch, now, cancellationToken);
        }

        // Текущий пароль проверяется раньше политики нового: отказ не зависит от нового пароля.
        if (PasswordPolicy.Validate(newPassword, account.Nickname) is { } weak)
        {
            return await FailAsync(accountId, weak, now, cancellationToken);
        }

        var newHash = await _hasher.HashAsync(newPassword, cancellationToken);
        var updated = account.WithPasswordChanged(now);

        var result = await _unitOfWork.ExecuteAsync(
            async token =>
            {
                if (!await _accounts.UpdateAsync(updated, account.Version, token))
                {
                    return IdentityResult.Fail(IdentityError.ConcurrencyConflict);
                }

                await _passwords.SaveAsync(new PasswordCredential(accountId, newHash, now), token);

                // Токены, выданные до смены пароля, перестают действовать во всех остальных сессиях.
                if (keptSessionId == 0)
                {
                    await _sessions.RevokeAllAsync(accountId, now, token);
                }
                else
                {
                    await _sessions.RevokeAllExceptAsync(accountId, keptSessionId, now, token);
                }

                return IdentityResult.Ok();
            },
            cancellationToken);

        var error = result.Error;
        await _audit.WriteAsync(
            error is { } code
                ? IdentityAuditEvent.PasswordChangeFailed(accountId, code, now)
                : IdentityAuditEvent.PasswordChanged(accountId, now),
            cancellationToken);
        return result;
    }

    private async Task<IdentityResult> FailAsync(
        AccountId accountId,
        IdentityError error,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await _audit.WriteAsync(IdentityAuditEvent.PasswordChangeFailed(accountId, error, now), cancellationToken);
        return IdentityResult.Fail(error);
    }
}
