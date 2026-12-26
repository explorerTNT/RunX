using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Adapters.Memory;

/// <summary>
/// ВРЕМЕННОЕ хранилище аккаунтов в памяти процесса, пока не готовы <c>RunX.Identity</c>
/// и <c>RunX.Infrastructure</c> с PostgreSQL. Данные пропадают при перезапуске и не покидают
/// процесс. Потокобезопасно: все обращения идут через таблицу под замком.
/// </summary>
public sealed class InMemoryAccountStore : IAccountStore
{
    private readonly MemoryTable<Account> _table = new(account => account.Id);

    /// <inheritdoc />
    public Task<Account?> GetAsync(Guid accountId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_table.Get(accountId));
    }

    /// <inheritdoc />
    public Task<Page<Account>> SearchAsync(AccountQuery query, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(page);
        cancellationToken.ThrowIfCancellationRequested();

        var filtered = _table.Snapshot()
            .Where(query.Matches)
            .OrderByDescending(account => account.CreatedAt)
            .ThenBy(account => account.Id)
            .ToArray();
        var items = filtered.Skip(page.Offset).Take(page.Size).ToArray();
        return Task.FromResult(Page<Account>.Create(items, page, filtered.Length));
    }

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<Guid, string>> GetNicknamesAsync(
        IReadOnlyCollection<Guid> accountIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(accountIds);
        cancellationToken.ThrowIfCancellationRequested();

        var nicknames = new Dictionary<Guid, string>();
        foreach (var accountId in accountIds.Distinct())
        {
            var account = _table.Get(accountId);
            if (account is not null)
            {
                nicknames[accountId] = account.Nickname;
            }
        }

        return Task.FromResult<IReadOnlyDictionary<Guid, string>>(nicknames);
    }

    /// <inheritdoc />
    public Task<int> CountAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_table.Count);
    }

    /// <inheritdoc />
    public Task<int> CountBlockedAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_table.Snapshot().Count(account => account.IsBlocked));
    }

    /// <inheritdoc />
    public Task UpsertAsync(Account account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        cancellationToken.ThrowIfCancellationRequested();
        _table.Upsert(account);
        return Task.CompletedTask;
    }
}
