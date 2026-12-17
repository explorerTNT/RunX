using RunX.ConsoleServices.Domain;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Коды привязки консоли в памяти процесса. Они живут сутки и выдаёт их администратор,
/// поэтому их немного: истёкшие записи удаляются при каждом сохранении и поиске. Число
/// записей ограничено, чтобы выдача не заняла всю память. Потокобезопасно.
/// </summary>
public sealed class InMemoryLinkCodeStore : ILinkCodeStore
{
    /// <summary>Наибольшее число кодов в памяти. При превышении самые старые вытесняются.</summary>
    public const int MaxCodes = 10_000;

    private readonly object _gate = new();
    private readonly TimeProvider _clock;
    private readonly Dictionary<string, AccountLinkCodeEntry> _entries = new(StringComparer.Ordinal);
    private readonly Queue<string> _order = new();

    /// <summary>Создаёт пустое хранилище с часами для поиска истёкших кодов.</summary>
    public InMemoryLinkCodeStore(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <summary>Число записей в памяти.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count;
            }
        }
    }

    /// <inheritdoc />
    public Task SaveAsync(AccountLinkCodeEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            RemoveExpired(_clock.GetUtcNow());
            if (_entries.TryAdd(entry.CodeHash, entry))
            {
                _order.Enqueue(entry.CodeHash);
            }
            else
            {
                _entries[entry.CodeHash] = entry;
            }

            while (_entries.Count > MaxCodes)
            {
                _entries.Remove(_order.Dequeue());
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<AccountLinkCodeEntry?> FindActiveAsync(string codeHash, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(codeHash);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            RemoveExpired(now);
            if (_entries.TryGetValue(codeHash, out var entry) && !entry.IsExpiredAt(now))
            {
                return Task.FromResult<AccountLinkCodeEntry?>(entry);
            }
        }

        return Task.FromResult<AccountLinkCodeEntry?>(null);
    }

    // Срок у всех кодов одинаковый, поэтому очередь идёт в порядке истечения.
    private void RemoveExpired(DateTimeOffset now)
    {
        while (_order.TryPeek(out var oldest))
        {
            if (_entries.TryGetValue(oldest, out var entry) && !entry.IsExpiredAt(now))
            {
                break;
            }

            _order.Dequeue();
            _entries.Remove(oldest);
        }
    }
}
