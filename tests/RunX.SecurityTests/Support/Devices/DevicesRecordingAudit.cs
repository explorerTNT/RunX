using RunX.Devices.Ports;

namespace RunX.SecurityTests.Support.Devices;

/// <summary>Аудит Devices, который запоминает события. Потокобезопасен.</summary>
internal sealed class DevicesRecordingAudit : IDeviceAudit
{
    private readonly List<DeviceAuditEvent> _events = [];

    /// <summary>Записанные события.</summary>
    public IReadOnlyList<DeviceAuditEvent> Events
    {
        get
        {
            lock (_events)
            {
                return _events.ToArray();
            }
        }
    }

    /// <inheritdoc />
    public ValueTask WriteAsync(DeviceAuditEvent auditEvent, CancellationToken cancellationToken)
    {
        lock (_events)
        {
            _events.Add(auditEvent);
        }

        return ValueTask.CompletedTask;
    }
}
