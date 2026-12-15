namespace RunX.Admin.Adapters.Memory;

/// <summary>
/// Потокобезопасная таблица в памяти с доступом по идентификатору. Общая основа временных
/// хранилищ: все операции идут под одним замком, а чтение возвращает копии, поэтому
/// вызывающий не может изменить состояние таблицы в обход порта.
/// </summary>
/// <typeparam name="T">Тип записи с идентификатором.</typeparam>
internal sealed class MemoryTable<T>
{
    private readonly object _gate = new();
    private readonly Func<T, Guid> _key;
    private readonly Dictionary<Guid, T> _items = [];

    /// <summary>Создаёт таблицу с функцией извлечения идентификатора из записи.</summary>
    public MemoryTable(Func<T, Guid> key)
    {
        ArgumentNullException.ThrowIfNull(key);
        _key = key;
    }

    /// <summary>Число записей.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _items.Count;
            }
        }
    }

    /// <summary>Запись по идентификатору или null, если её нет.</summary>
    public T? Get(Guid id)
    {
        lock (_gate)
        {
            return _items.TryGetValue(id, out var item) ? item : default;
        }
    }

    /// <summary>Копия всех записей на момент вызова.</summary>
    public T[] Snapshot()
    {
        lock (_gate)
        {
            return _items.Values.ToArray();
        }
    }

    /// <summary>Добавляет запись или заменяет существующую с тем же идентификатором.</summary>
    public void Upsert(T item)
    {
        lock (_gate)
        {
            _items[_key(item)] = item;
        }
    }

    /// <summary>Добавляет или заменяет набор записей одной операцией.</summary>
    public void UpsertMany(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        lock (_gate)
        {
            foreach (var item in items)
            {
                _items[_key(item)] = item;
            }
        }
    }
}
