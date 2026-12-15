using RunX.Devices.Domain;
using RunX.Devices.Ports;

namespace RunX.UnitTests.Support.Devices;

/// <summary>
/// Учёт сессий устройств в памяти: идентификаторы сессий, выданных каждому устройству,
/// в порядке выдачи. Потокобезопасно.
/// </summary>
internal sealed class MemoryDeviceSessionStore : IDeviceSessionStore
{
    private readonly object _gate = new();
    private readonly MemoryDeviceUnitOfWork? _log;
    private readonly List<(DeviceId DeviceId, ulong SessionId)> _entries = [];

    /// <summary>Создаёт пустое хранилище. <paramref name="log"/> получает записи об операциях.</summary>
    public MemoryDeviceSessionStore(MemoryDeviceUnitOfWork? log = null)
    {
        _log = log;
    }

    /// <inheritdoc />
    public Task AddAsync(DeviceId deviceId, ulong sessionId, CancellationToken cancellationToken)
    {
        _log?.Record("deviceSessions.add");
        lock (_gate)
        {
            if (!_entries.Contains((deviceId, sessionId)))
            {
                _entries.Add((deviceId, sessionId));
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<ulong>> ListAsync(DeviceId deviceId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<ulong>>(
                _entries.Where(entry => entry.DeviceId == deviceId).Select(entry => entry.SessionId).ToArray());
        }
    }
}
