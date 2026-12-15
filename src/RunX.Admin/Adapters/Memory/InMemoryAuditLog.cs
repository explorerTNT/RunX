using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Adapters.Memory;

/// <summary>
/// ВРЕМЕННЫЙ журнал аудита в памяти процесса, пока не готова PostgreSQL в
/// <c>RunX.Infrastructure</c>. Записи не переживают перезапуск и ограничены по числу,
/// поэтому в боевом режиме нужен постоянный журнал. Потокобезопасно, только добавление.
/// </summary>
public sealed class InMemoryAuditLog : IAuditLog
{
    /// <summary>Сколько последних записей хранится в памяти.</summary>
    public const int MaxEntries = 10_000;

    private readonly object _gate = new();
    private readonly List<AuditEntry> _entries = [];
    private long _lastId;

    /// <summary>Число записей в журнале.</summary>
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
    public Task RecordAsync(AuditEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            _entries.Add(entry with { Id = ++_lastId });
            if (_entries.Count > MaxEntries)
            {
                _entries.RemoveRange(0, _entries.Count - MaxEntries);
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<Page<AuditEntry>> QueryAsync(AuditFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(page);
        cancellationToken.ThrowIfCancellationRequested();

        AuditEntry[] filtered;
        lock (_gate)
        {
            filtered = _entries
                .Where(entry => Matches(entry, filter))
                .OrderByDescending(entry => entry.Id)
                .ToArray();
        }

        var items = filtered.Skip(page.Offset).Take(page.Size).ToArray();
        return Task.FromResult(Page<AuditEntry>.Create(items, page, filtered.Length));
    }

    // Фильтр по администратору без учёта регистра, точному действию и диапазону дат по UTC.
    private static bool Matches(AuditEntry entry, AuditFilter filter)
    {
        if (filter.AdminName is { } admin
            && !entry.AdminName.Contains(admin, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (filter.Action is { } action && !string.Equals(entry.Action, action, StringComparison.Ordinal))
        {
            return false;
        }

        if (filter.FromUtc is { } from && entry.OccurredAt < from)
        {
            return false;
        }

        if (filter.ToUtcExclusive is { } to && entry.OccurredAt >= to)
        {
            return false;
        }

        return true;
    }
}
