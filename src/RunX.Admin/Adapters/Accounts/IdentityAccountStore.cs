using RunX.Admin.Domain;
using RunX.Admin.Ports;
using RunX.Identity.Ports;
using AccountId = RunX.Identity.Domain.AccountId;
using AccountStatus = RunX.Identity.Domain.AccountStatus;
using IdentityAccount = RunX.Identity.Domain.Account;

namespace RunX.Admin.Adapters.Accounts;

/// <summary>
/// Хранилище аккаунтов панели над настоящим хранилищем Identity (<see cref="IAccountRepository"/>):
/// панель показывает те же аккаунты RunX, с которыми работают вход, привязка консоли и сервер NPLN.
/// Пока только читает: блокировка и смена роли означают запись состояния в Identity с контролем
/// версии, которого у модели панели нет, поэтому <see cref="UpsertAsync"/> отклоняется, а команды
/// панели отвечают отказом с пояснением. Перечисление идёт страницами, потому что у порта Identity
/// нет счётчика: для хранилища в памяти это дёшево, для базы понадобится отдельный запрос.
/// </summary>
public sealed class IdentityAccountStore : IAccountStore
{
    /// <summary>Размер страницы перечисления аккаунтов.</summary>
    public const int PageSize = 512;

    private readonly IAccountRepository _accounts;

    /// <summary>Создаёт хранилище над портом аккаунтов Identity.</summary>
    public IdentityAccountStore(IAccountRepository accounts)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        _accounts = accounts;
    }

    /// <inheritdoc />
    public async Task<Account?> GetAsync(Guid accountId, CancellationToken cancellationToken)
    {
        // GUID построен не из идентификатора RunX: такого аккаунта в Identity быть не может.
        if (RunXAccountId.ToValue(accountId) is not { } value)
        {
            return null;
        }

        var account = await _accounts.FindByIdAsync(new AccountId(value), cancellationToken);
        return account is null ? null : Map(account);
    }

    /// <inheritdoc />
    public async Task<Page<Account>> SearchAsync(AccountQuery query, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(page);

        var filtered = (await ListAsync(cancellationToken))
            .Where(query.Matches)
            .OrderByDescending(account => account.CreatedAt)
            .ThenBy(account => account.Id)
            .ToArray();
        var items = filtered.Skip(page.Offset).Take(page.Size).ToArray();
        return Page<Account>.Create(items, page, filtered.Length);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, string>> GetNicknamesAsync(
        IReadOnlyCollection<Guid> accountIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(accountIds);

        var nicknames = new Dictionary<Guid, string>();
        foreach (var accountId in accountIds.Distinct())
        {
            if (await GetAsync(accountId, cancellationToken) is { } account)
            {
                nicknames[accountId] = account.Nickname;
            }
        }

        return nicknames;
    }

    /// <inheritdoc />
    public async Task<int> CountAsync(CancellationToken cancellationToken) => (await ListAsync(cancellationToken)).Count;

    /// <inheritdoc />
    public async Task<int> CountBlockedAsync(CancellationToken cancellationToken) =>
        (await ListAsync(cancellationToken)).Count(account => account.IsBlocked);

    /// <inheritdoc />
    public Task UpsertAsync(Account account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        cancellationToken.ThrowIfCancellationRequested();
        throw new NotSupportedException(IAccountEditing.ReadOnlyMessage);
    }

    // Перечисление страницами до первой неполной страницы: порт Identity отдаёт только страницы.
    private async Task<List<Account>> ListAsync(CancellationToken cancellationToken)
    {
        var all = new List<Account>();
        for (var offset = 0; ; offset += PageSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = await _accounts.ListAsync(offset, PageSize, cancellationToken);
            all.EnsureCapacity(all.Count + page.Count);
            foreach (var account in page)
            {
                all.Add(Map(account));
            }

            if (page.Count < PageSize)
            {
                return all;
            }
        }
    }

    // Роли в Identity нет: все аккаунты панели получают роль игрока. Отключённый и удалённый
    // аккаунт не пропускает вход, поэтому для панели оба заблокированы, а состояние хранится отдельно.
    private static Account Map(IdentityAccount account) =>
        new(
            RunXAccountId.ToGuid(account.Id.Value),
            account.Nickname.Display,
            AccountRole.User,
            account.Status != AccountStatus.Active,
            account.CreatedAt,
            account.UpdatedAt)
        {
            State = account.Status switch
            {
                AccountStatus.Active => AccountState.Active,
                AccountStatus.Disabled => AccountState.Disabled,
                _ => AccountState.Deleted,
            },
        };
}
