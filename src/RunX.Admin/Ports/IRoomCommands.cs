using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>
/// Порт действий администратора над игровыми комнатами: список и закрытие.
/// </summary>
public interface IRoomCommands
{
    /// <summary>Возвращает страницу списка комнат.</summary>
    Task<Page<Room>> ListAsync(PageRequest page, CancellationToken cancellationToken);

    /// <summary>Закрывает комнату: игроков из неё отключает Matchmaking.</summary>
    Task<CommandResult> CloseAsync(Guid roomId, AdminActor actor, CancellationToken cancellationToken);
}
