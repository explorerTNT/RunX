using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.DomainServices;

/// <summary>Действия администратора над устройствами: список и отзыв с записью в аудит.</summary>
public sealed class DeviceCommands(IDeviceStore devices, IAuditLog audit, IAdminClock clock) : IDeviceCommands
{
    /// <inheritdoc />
    public Task<Page<Device>> ListAsync(PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        return devices.ListAsync(page, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CommandResult> RevokeAsync(Guid deviceId, AdminActor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        var device = await devices.GetAsync(deviceId, cancellationToken);
        if (device is null)
        {
            return CommandResult.NotFound();
        }

        if (device.IsRevoked)
        {
            return CommandResult.InvalidState("Устройство уже отозвано.");
        }

        var now = clock.UtcNow;
        await devices.UpsertAsync(device.WithRevoked(now), cancellationToken);
        await audit.RecordAsync(
            AuditEntry.Pending(
                now,
                actor,
                AdminActions.RevokeDevice,
                AuditTarget.Device,
                deviceId.ToString("D"),
                $"Владелец: {device.OwnerAccountId:D}."),
            cancellationToken);
        return CommandResult.Applied();
    }
}
