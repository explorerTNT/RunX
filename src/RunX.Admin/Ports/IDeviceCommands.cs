using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>
/// Порт действий администратора над устройствами: список и отзыв.
/// </summary>
public interface IDeviceCommands
{
    /// <summary>Возвращает страницу списка устройств.</summary>
    Task<Page<Device>> ListAsync(PageRequest page, CancellationToken cancellationToken);

    /// <summary>Отзывает устройство: оно больше не сможет проходить проверку.</summary>
    Task<CommandResult> RevokeAsync(Guid deviceId, AdminActor actor, CancellationToken cancellationToken);
}
