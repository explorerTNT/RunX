using RunX.Devices.Ports;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.Devices.Domain;

/// <summary>
/// Сценарий отзыва устройства: устройство помечается отозванным, после чего отзываются
/// все сессии, выданные ему при входе по ключу. Отозвать может только владелец: чужое
/// устройство неотличимо от неизвестного. Отзыв окончательный: отозванное устройство
/// не входит по ключу и не привязывается снова с тем же ключом.
/// </summary>
public sealed class DeviceRevocationService
{
    private readonly IDeviceRepository _devices;
    private readonly IDeviceSessionStore _deviceSessions;
    private readonly ISessionIssuer _sessionIssuer;
    private readonly IIdentityClock _clock;
    private readonly IDeviceAudit _audit;

    /// <summary>Создаёт сценарий отзыва.</summary>
    public DeviceRevocationService(
        IDeviceRepository devices,
        IDeviceSessionStore deviceSessions,
        ISessionIssuer sessionIssuer,
        IIdentityClock clock,
        IDeviceAudit audit)
    {
        ArgumentNullException.ThrowIfNull(devices);
        ArgumentNullException.ThrowIfNull(deviceSessions);
        ArgumentNullException.ThrowIfNull(sessionIssuer);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(audit);

        _devices = devices;
        _deviceSessions = deviceSessions;
        _sessionIssuer = sessionIssuer;
        _clock = clock;
        _audit = audit;
    }

    /// <summary>Отзывает устройство аккаунта вместе с его сессиями и возвращает отозванное устройство.</summary>
    /// <remarks>
    /// Ошибки: <see cref="DevicesError.DeviceUnknown"/> (устройство неизвестно или чужое),
    /// <see cref="DevicesError.DeviceRevoked"/> (уже отозвано).
    /// </remarks>
    public async Task<DevicesResult<Device>> RevokeAsync(AccountId ownerId, DeviceId deviceId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = _clock.UtcNow;
        var device = await _devices.FindByIdAsync(deviceId, cancellationToken);

        // Вызывающему нельзя узнать, существует ли устройство другого аккаунта.
        if (device is null || device.OwnerId != ownerId)
        {
            return await RejectAsync(ownerId, deviceId, DevicesError.DeviceUnknown, now, cancellationToken);
        }

        // RevokeAsync возвращает false, если устройство отозвали конкурентно между чтением и отзывом.
        var revokedByThisCall = !device.IsRevoked && await _devices.RevokeAsync(deviceId, now, cancellationToken);

        // Устройство уже помечено отозванным: вход по ключу больше не выдаст ему сессию, поэтому
        // прочитанный список закрывает все сессии устройства. Повторный отзыв отказывает, но сессии
        // закрывает: первая попытка могла прерваться до их отзыва.
        var sessionIds = await RevokeSessionsAsync(device, cancellationToken);
        if (!revokedByThisCall)
        {
            return await RejectAsync(ownerId, deviceId, DevicesError.DeviceRevoked, now, cancellationToken);
        }

        await _audit.WriteAsync(
            DeviceAuditEvent.DeviceRevoked(deviceId, ownerId, sessionIds, now),
            cancellationToken);
        return DevicesResult<Device>.Ok(device.Revoke(now));
    }

    // Отзыв неизвестной, чужой или уже отозванной сессии ничего не делает, поэтому ошибок здесь не возникает.
    // Возвращает число обработанных сессий устройства.
    private async Task<int> RevokeSessionsAsync(Device device, CancellationToken cancellationToken)
    {
        var sessionIds = await _deviceSessions.ListAsync(device.Id, cancellationToken);
        foreach (var sessionId in sessionIds)
        {
            await _sessionIssuer.RevokeAsync(device.OwnerId, sessionId, cancellationToken);
        }

        return sessionIds.Count;
    }

    // Отказ попадает в аудит: аккаунт, устройство и причина.
    private async Task<DevicesResult<Device>> RejectAsync(
        AccountId ownerId,
        DeviceId deviceId,
        DevicesError error,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await _audit.WriteAsync(DeviceAuditEvent.RevocationRejected(ownerId, deviceId, error, now), cancellationToken);
        return DevicesResult<Device>.Fail(error);
    }
}
