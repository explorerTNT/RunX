using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>
/// Порт хранилища аккаунтов для команд панели. Это порт данных, а не интерфейс модуля
/// <c>RunX.Identity</c>: когда модуль готов, адаптер обращается к нему или к его базе.
/// </summary>
public interface IAccountStore
{
    /// <summary>Возвращает аккаунт или null, если он не найден.</summary>
    Task<Account?> GetAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>Ищет аккаунты по фильтру и возвращает страницу списка.</summary>
    Task<Page<Account>> SearchAsync(AccountQuery query, PageRequest page, CancellationToken cancellationToken);

    /// <summary>Возвращает ники по идентификаторам; неизвестные идентификаторы пропускаются.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetNicknamesAsync(
        IReadOnlyCollection<Guid> accountIds,
        CancellationToken cancellationToken);

    /// <summary>Всего аккаунтов.</summary>
    Task<int> CountAsync(CancellationToken cancellationToken);

    /// <summary>Заблокированных аккаунтов.</summary>
    Task<int> CountBlockedAsync(CancellationToken cancellationToken);

    /// <summary>Сохраняет аккаунт: новый добавляется, существующий заменяется по идентификатору.</summary>
    Task UpsertAsync(Account account, CancellationToken cancellationToken);
}
