using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.Identity.Adapters;

/// <summary>
/// Доступ других модулей к аккаунтам через хранилище Identity: отдаёт только активные
/// аккаунты, отключённые и удалённые выглядят как отсутствующие.
/// </summary>
public sealed class AccountDirectory : IAccountDirectory
{
    private readonly IAccountRepository _accounts;

    /// <summary>Создает каталог аккаунтов поверх хранилища.</summary>
    public AccountDirectory(IAccountRepository accounts)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        _accounts = accounts;
    }

    /// <inheritdoc />
    public async ValueTask<AccountDirectoryEntry?> FindActiveAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var account = await _accounts.FindByIdAsync(accountId, cancellationToken);
        return account is { Status: AccountStatus.Active }
            ? new AccountDirectoryEntry(account.Id, account.Nickname.Display)
            : null;
    }
}
