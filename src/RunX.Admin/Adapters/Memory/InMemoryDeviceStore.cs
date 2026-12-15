using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Adapters.Memory;

/// <summary>
/// ВРЕМЕННОЕ хранилище устройств в памяти процесса, пока не готов <c>RunX.Devices</c>.
/// Данные пропадают при перезапуске. Потокобезопасно.
/// </summary>
public sealed class InMemoryDeviceStore : IDeviceStore
{
    private readonly MemoryTable<Device> _table = new(device => device.Id);

    /// <inheritdoc />
    public Task<Device?> GetAsync(Guid deviceId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_table.Get(deviceId));
    }

    /// <inheritdoc />
    public Task<Page<Device>> ListAsync(PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        cancellationToken.ThrowIfCancellationRequested();

        var ordered = Order(_table.Snapshot());
        var items = ordered.Skip(page.Offset).Take(page.Size).ToArray();
        return Task.FromResult(Page<Device>.Create(items, page, ordered.Length));
    }

    /// <inheritdoc />
    public Task<int> CountAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_table.Count);
    }

    /// <inheritdoc />
    public Task<int> CountRevokedAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_table.Snapshot().Count(device => device.IsRevoked));
    }

    /// <inheritdoc />
    public Task UpsertAsync(Device device, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(device);
        cancellationToken.ThrowIfCancellationRequested();
        _table.Upsert(device);
        return Task.CompletedTask;
    }

    private static Device[] Order(IEnumerable<Device> devices) =>
        devices.OrderByDescending(device => device.CreatedAt).ThenBy(device => device.Id).ToArray();
}
