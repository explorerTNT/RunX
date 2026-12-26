using RunX.Admin.Ports;

namespace RunX.Admin.Adapters.Memory;

/// <summary>
/// ВРЕМЕННЫЙ источник профилей консоли в памяти панели: пуст, пока службы консоли не подключены,
/// и заполняется только демо-режимом. Потокобезопасен.
/// </summary>
public sealed class InMemoryConsoleProfileSource : IConsoleProfileSource
{
    private readonly object _gate = new();
    private readonly List<ConsoleProfileEntry> _entries = [];

    /// <summary>Число записей.</summary>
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

    /// <summary>Добавляет запись в конец списка.</summary>
    public void Add(ConsoleProfileEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        lock (_gate)
        {
            _entries.Add(entry);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<ConsoleProfileEntry>> ListAsync(int offset, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<ConsoleProfileEntry>>(_entries.Skip(offset).Take(limit).ToArray());
        }
    }
}
