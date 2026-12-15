using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.DomainServices;

/// <summary>Действия администратора над комнатами: список и закрытие с записью в аудит.</summary>
public sealed class RoomCommands(IRoomStore rooms, IAuditLog audit, IAdminClock clock) : IRoomCommands
{
    /// <inheritdoc />
    public Task<Page<Room>> ListAsync(PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        return rooms.ListAsync(page, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CommandResult> CloseAsync(Guid roomId, AdminActor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        var room = await rooms.GetAsync(roomId, cancellationToken);
        if (room is null)
        {
            return CommandResult.NotFound();
        }

        if (room.IsClosed)
        {
            return CommandResult.InvalidState("Комната уже закрыта.");
        }

        var now = clock.UtcNow;
        await rooms.UpsertAsync(room.WithClosed(now), cancellationToken);
        await audit.RecordAsync(
            AuditEntry.Pending(
                now,
                actor,
                AdminActions.CloseRoom,
                AuditTarget.Room,
                roomId.ToString("D"),
                $"Игра: {room.Game}, игроков: {room.PlayerCount}."),
            cancellationToken);
        return CommandResult.Applied();
    }
}
