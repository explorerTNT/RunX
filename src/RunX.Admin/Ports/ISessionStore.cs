using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>
/// Порт хранилища сессий и билетов. Когда модуль <c>RunX.Identity</c> готов, адаптер
/// обращается к нему.
/// </summary>
public interface ISessionStore
{
    /// <summary>Возвращает сессию или билет или null, если запись не найдена.</summary>
    Task<Session?> GetAsync(Guid sessionId, CancellationToken cancellationToken);

    /// <summary>Возвращает страницу списка записей заданного вида, от новых к старым.</summary>
    Task<Page<Session>> ListAsync(SessionKind kind, PageRequest page, CancellationToken cancellationToken);

    /// <summary>Число неотозванных записей заданного вида для аккаунта или для всех, если владелец null.</summary>
    Task<int> CountActiveAsync(SessionKind kind, Guid? ownerAccountId, CancellationToken cancellationToken);

    /// <summary>
    /// Отзывает все действующие записи аккаунта и возвращает число отозванных сессий и билетов.
    /// </summary>
    Task<(int Sessions, int Tickets)> RevokeAllForOwnerAsync(
        Guid ownerAccountId,
        DateTimeOffset revokedAt,
        CancellationToken cancellationToken);

    /// <summary>Сохраняет запись: новая добавляется, существующая заменяется по идентификатору.</summary>
    Task UpsertAsync(Session session, CancellationToken cancellationToken);
}
