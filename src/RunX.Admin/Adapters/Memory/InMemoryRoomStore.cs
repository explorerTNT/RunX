using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Adapters.Memory;

/// <summary>
/// ВРЕМЕННОЕ хранилище игровых комнат в памяти процесса, пока не готов <c>RunX.Matchmaking</c>.
/// Закрытие комнаты здесь только меняет признак: игроков отключит модуль matchmaking, когда
/// он подключит этот порт. Потокобезопасно.
/// </summary>
public sealed class InMemoryRoomStore : IRoomStore
{
    private readonly MemoryTable<Room> _table = new(room => room.Id);

    /// <inheritdoc />
    public Task<Room?> GetAsync(Guid roomId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_table.Get(roomId));
    }

    /// <inheritdoc />
    public Task<Page<Room>> ListAsync(PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        cancellationToken.ThrowIfCancellationRequested();

        var ordered = _table.Snapshot()
            .OrderByDescending(room => room.CreatedAt)
            .ThenBy(room => room.Id)
            .ToArray();
        var items = ordered.Skip(page.Offset).Take(page.Size).ToArray();
        return Task.FromResult(Page<Room>.Create(items, page, ordered.Length));
    }

    /// <inheritdoc />
    public Task<int> CountOpenAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_table.Snapshot().Count(room => !room.IsClosed));
    }

    /// <inheritdoc />
    public Task UpsertAsync(Room room, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(room);
        cancellationToken.ThrowIfCancellationRequested();
        _table.Upsert(room);
        return Task.CompletedTask;
    }
}
