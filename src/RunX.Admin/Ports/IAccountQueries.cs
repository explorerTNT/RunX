using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>
/// Порт чтения аккаунтов для списка и карточки. Возвращает только собственные аккаунты RunX.
/// </summary>
public interface IAccountQueries
{
    /// <summary>Ищет аккаунты по фильтру и возвращает страницу списка.</summary>
    Task<Page<Account>> SearchAsync(AccountQuery query, PageRequest page, CancellationToken cancellationToken);

    /// <summary>Возвращает аккаунт или null, если он не найден.</summary>
    Task<Account?> GetAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>Возвращает ники по идентификаторам аккаунтов; неизвестные идентификаторы пропускаются.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetNicknamesAsync(
        IReadOnlyCollection<Guid> accountIds,
        CancellationToken cancellationToken);
}
