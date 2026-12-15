using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.DomainServices;

/// <summary>
/// Действия администратора над аккаунтом. Каждое изменение записывается в аудит, а блокировка
/// дополнительно отзывает действующие сессии и билеты, чтобы заблокированный игрок сразу
/// потерял доступ.
/// </summary>
public sealed class AccountCommands(
    IAccountStore accounts,
    ISessionStore sessions,
    IAuditLog audit,
    IAdminClock clock) : IAccountCommands
{
    /// <inheritdoc />
    public async Task<CommandResult> BlockAsync(Guid accountId, AdminActor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        var account = await accounts.GetAsync(accountId, cancellationToken);
        if (account is null)
        {
            return CommandResult.NotFound();
        }

        if (account.IsBlocked)
        {
            return CommandResult.InvalidState("Аккаунт уже заблокирован.");
        }

        var now = clock.UtcNow;
        await accounts.UpsertAsync(account.WithBlocked(true, now), cancellationToken);
        var revoked = await sessions.RevokeAllForOwnerAsync(accountId, now, cancellationToken);
        await audit.RecordAsync(
            AuditEntry.Pending(
                now,
                actor,
                AdminActions.BlockAccount,
                AuditTarget.Account,
                accountId.ToString("D"),
                $"Отозвано сессий: {revoked.Sessions}, билетов: {revoked.Tickets}."),
            cancellationToken);
        return CommandResult.Applied();
    }

    /// <inheritdoc />
    public async Task<CommandResult> UnblockAsync(Guid accountId, AdminActor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        var account = await accounts.GetAsync(accountId, cancellationToken);
        if (account is null)
        {
            return CommandResult.NotFound();
        }

        if (!account.IsBlocked)
        {
            return CommandResult.InvalidState("Аккаунт не заблокирован.");
        }

        var now = clock.UtcNow;
        await accounts.UpsertAsync(account.WithBlocked(false, now), cancellationToken);
        await audit.RecordAsync(
            AuditEntry.Pending(now, actor, AdminActions.UnblockAccount, AuditTarget.Account, accountId.ToString("D"), null),
            cancellationToken);
        return CommandResult.Applied();
    }

    /// <inheritdoc />
    public async Task<CommandResult> ChangeRoleAsync(
        Guid accountId,
        AccountRole role,
        AdminActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (!Enum.IsDefined(role))
        {
            return CommandResult.InvalidState("Такой роли не существует.");
        }

        var account = await accounts.GetAsync(accountId, cancellationToken);
        if (account is null)
        {
            return CommandResult.NotFound();
        }

        if (account.Role == role)
        {
            return CommandResult.InvalidState("Аккаунт уже имеет эту роль.");
        }

        var now = clock.UtcNow;
        await accounts.UpsertAsync(account.WithRole(role, now), cancellationToken);
        await audit.RecordAsync(
            AuditEntry.Pending(
                now,
                actor,
                AdminActions.ChangeAccountRole,
                AuditTarget.Account,
                accountId.ToString("D"),
                $"Роль: {account.Role} -> {role}."),
            cancellationToken);
        return CommandResult.Applied();
    }
}
