using RunX.Devices.Ports;

namespace RunX.UnitTests.Support.Devices;

/// <summary>
/// Аудит, который запоминает события Devices в порядке поступления.
/// </summary>
internal sealed class RecordingDeviceAudit : IDeviceAudit
{
    private readonly List<DeviceAuditEvent> _events = [];

    /// <summary>Записанные события.</summary>
    public IReadOnlyList<DeviceAuditEvent> Events => _events;

    /// <inheritdoc />
    public ValueTask WriteAsync(DeviceAuditEvent auditEvent, CancellationToken cancellationToken)
    {
        _events.Add(auditEvent);
        return ValueTask.CompletedTask;
    }
}
