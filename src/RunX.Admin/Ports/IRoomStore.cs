using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>
/// Порт хранилища игровых комнат. Когда модуль <c>RunX.Matchmaking</c> готов, адаптер
/// обращается к нему, а закрытие комнаты отключает игроков.
/// </summary>
public interface IRoomStore
{
    /// <summary>Возвращает комнату или null, если она не найдена.</summary>
    Task<Room?> GetAsync(Guid roomId, CancellationToken cancellationToken);

    /// <summary>Возвращает страницу списка комнат, от новых к старым.</summary>
    Task<Page<Room>> ListAsync(PageRequest page, CancellationToken cancellationToken);

    /// <summary>Число открытых комнат.</summary>
    Task<int> CountOpenAsync(CancellationToken cancellationToken);

    /// <summary>Сохраняет комнату: новая добавляется, существующая заменяется по идентификатору.</summary>
    Task UpsertAsync(Room room, CancellationToken cancellationToken);
}
