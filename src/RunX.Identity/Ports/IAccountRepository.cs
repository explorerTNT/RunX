using RunX.Identity.Domain;

namespace RunX.Identity.Ports;

/// <summary>
/// Порт хранилища аккаунтов. Ник уникален без учёта регистра, поэтому поиск идёт
/// по нормализованной форме, а добавление отклоняется хранилищем, если ник уже занят.
/// </summary>
public interface IAccountRepository
{
    /// <summary>Находит аккаунт по идентификатору или возвращает null.</summary>
    Task<Account?> FindByIdAsync(AccountId accountId, CancellationToken cancellationToken);

    /// <summary>Находит аккаунт по нормализованному нику или возвращает null.</summary>
    Task<Account?> FindByNicknameAsync(string normalizedNickname, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает страницу списка аккаунтов по возрастанию идентификатора:
    /// пропускает <paramref name="offset"/> записей и отдаёт до <paramref name="limit"/> записей.
    /// </summary>
    Task<IReadOnlyList<Account>> ListAsync(int offset, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет аккаунт. Возвращает false, если идентификатор или нормализованный ник уже заняты:
    /// два запроса регистрации с одним ником не могут оба пройти.
    /// </summary>
    Task<bool> TryAddAsync(Account account, CancellationToken cancellationToken);

    /// <summary>
    /// Обновляет аккаунт, если сохранённая версия равна <paramref name="expectedVersion"/>.
    /// Возвращает false, если версия изменилась (конкурентное изменение) или аккаунт не найден.
    /// </summary>
    Task<bool> UpdateAsync(Account account, long expectedVersion, CancellationToken cancellationToken);
}
