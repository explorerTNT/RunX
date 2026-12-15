using RunX.Identity.Ports;

namespace RunX.Identity.Domain;

/// <summary>
/// Сценарий смены состояния аккаунта. Отключение и удаление отзывают все сессии аккаунта;
/// удаление стирает учётные данные и окончательно. Удалённый аккаунт нельзя включить снова.
/// Повторная установка того же состояния ничего не меняет и не считается ошибкой.
/// </summary>
public sealed class AccountStatusService
{
    private readonly IAccountRepository _accounts;
    private readonly IPasswordRepository _passwords;
    private readonly ISessionRepository _sessions;
    private readonly IIdentityClock _clock;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdentityAudit _audit;

    /// <summary>Создаёт сценарий смены состояния.</summary>
    public AccountStatusService(
        IAccountRepository accounts,
        IPasswordRepository passwords,
        ISessionRepository sessions,
        IIdentityClock clock,
        IIdentityUnitOfWork unitOfWork,
        IIdentityAudit audit)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(passwords);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(audit);

        _accounts = accounts;
        _passwords = passwords;
        _sessions = sessions;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _audit = audit;
    }

    /// <summary>Отключает аккаунт и отзывает все его сессии.</summary>
    public Task<IdentityResult> DisableAsync(AccountId accountId, CancellationToken cancellationToken) =>
        ChangeStatusAsync(accountId, AccountStatus.Disabled, cancellationToken);

    /// <summary>Включает отключённый аккаунт. Сессии не восстанавливаются: клиент входит снова.</summary>
    public Task<IdentityResult> EnableAsync(AccountId accountId, CancellationToken cancellationToken) =>
        ChangeStatusAsync(accountId, AccountStatus.Active, cancellationToken);

    /// <summary>
    /// Помечает аккаунт удалённым, отзывает все его сессии и стирает хеш пароля.
    /// Ник остаётся занятым и не выдаётся повторно.
    /// </summary>
    public Task<IdentityResult> DeleteAsync(AccountId accountId, CancellationToken cancellationToken) =>
        ChangeStatusAsync(accountId, AccountStatus.Deleted, cancellationToken);

    // Смена состояния, отзыв сессий и удаление учётных данных проходят одной транзакцией.
    private async Task<IdentityResult> ChangeStatusAsync(
        AccountId accountId,
        AccountStatus target,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = _clock.UtcNow;
        var account = await _accounts.FindByIdAsync(accountId, cancellationToken);
        if (account is null)
        {
            return await RejectAsync(accountId, null, target, IdentityError.AccountDeleted, now, cancellationToken);
        }

        // Удаление окончательно: из состояния «удалён» аккаунт не выходит.
        if (account.Status == AccountStatus.Deleted && target != AccountStatus.Deleted)
        {
            return await RejectAsync(accountId, account.Status, target, IdentityError.AccountDeleted, now, cancellationToken);
        }

        var changed = account.Status != target;
        var updated = changed ? account.WithStatus(target, now) : account;

        var result = await _unitOfWork.ExecuteAsync(
            async token =>
            {
                if (changed && !await _accounts.UpdateAsync(updated, account.Version, token))
                {
                    return IdentityResult.Fail(IdentityError.ConcurrencyConflict);
                }

                // После отключения и удаления ни один токен аккаунта не действует.
                if (target is AccountStatus.Disabled or AccountStatus.Deleted)
                {
                    await _sessions.RevokeAllAsync(accountId, now, token);
                }

                // Удалённому аккаунту пароль больше не нужен.
                if (target == AccountStatus.Deleted)
                {
                    await _passwords.DeleteAsync(accountId, token);
                }

                return IdentityResult.Ok();
            },
            cancellationToken);
        if (!changed)
        {
            return result;
        }

        var error = result.Error;
        await _audit.WriteAsync(
            IdentityAuditEvent.AccountStatusChanged(accountId, account.Status, target, now, error),
            cancellationToken);
        return result;
    }

    private async Task<IdentityResult> RejectAsync(
        AccountId accountId,
        AccountStatus? previousStatus,
        AccountStatus target,
        IdentityError error,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await _audit.WriteAsync(
            IdentityAuditEvent.AccountStatusChanged(accountId, previousStatus, target, now, error),
            cancellationToken);
        return IdentityResult.Fail(error);
    }
}
