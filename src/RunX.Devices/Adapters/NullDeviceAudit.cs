using RunX.Devices.Ports;

namespace RunX.Devices.Adapters;

/// <summary>
/// Аудит, который отбрасывает все события. Подходит для тестов и для конфигураций без журнала.
/// </summary>
public sealed class NullDeviceAudit : IDeviceAudit
{
    /// <inheritdoc />
    public ValueTask WriteAsync(DeviceAuditEvent auditEvent, CancellationToken cancellationToken) =>
        ValueTask.CompletedTask;
}
