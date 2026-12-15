using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.DomainServices;

/// <summary>
/// Чтение аккаунтов для панели: напрямую обращается к порту хранилища, без своей логики.
/// </summary>
public sealed class AccountQueries(IAccountStore store) : IAccountQueries
{
    /// <inheritdoc />
    public Task<Page<Account>> SearchAsync(AccountQuery query, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(page);
        return store.SearchAsync(query, page, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Account?> GetAsync(Guid accountId, CancellationToken cancellationToken) =>
        store.GetAsync(accountId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<Guid, string>> GetNicknamesAsync(
        IReadOnlyCollection<Guid> accountIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(accountIds);
        return store.GetNicknamesAsync(accountIds, cancellationToken);
    }
}
