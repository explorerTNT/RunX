using System.Diagnostics.CodeAnalysis;

namespace RunX.Protocol.Domain;

/// <summary>
/// Реестр соединений сервера, включая не завершившие рукопожатие: по нему обход обслуживания
/// находит соединения для проверки таймеров. Заполнение ограничено, иначе число соединений
/// растёт без предела.
/// </summary>
public sealed class ConnectionRegistry
{
    private readonly object _gate = new();
    private readonly Dictionary<uint, NexConnection> _connections = [];
    private readonly int _capacity;
    private uint _lastId;

    /// <summary>Создаёт реестр, вмещающий не больше <paramref name="capacity"/> соединений.</summary>
    public ConnectionRegistry(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
    }

    /// <summary>Число соединений в реестре.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _connections.Count;
            }
        }
    }

    /// <summary>
    /// Добавляет соединение и присваивает ему уникальный номер, начиная с единицы.
    /// false, если реестр заполнен.
    /// </summary>
    public bool TryAdd(NexConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        lock (_gate)
        {
            if (_connections.Count >= _capacity)
            {
                return false;
            }

            var id = AllocateId();
            connection.Id = id;
            _connections.Add(id, connection);
            return true;
        }
    }

    /// <summary>Удаляет соединение. false, если его в реестре не было.</summary>
    public bool Remove(NexConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        lock (_gate)
        {
            return _connections.Remove(connection.Id);
        }
    }

    /// <summary>Ищет соединение по номеру.</summary>
    public bool TryGet(uint id, [NotNullWhen(true)] out NexConnection? connection)
    {
        lock (_gate)
        {
            return _connections.TryGetValue(id, out connection);
        }
    }

    /// <summary>Возвращает копию списка соединений: её можно обходить, не удерживая блокировку.</summary>
    public IReadOnlyList<NexConnection> Snapshot()
    {
        lock (_gate)
        {
            return _connections.Values.ToArray();
        }
    }

    // Номера идут по кругу: после заворота пропускаются ноль и занятые номера.
    private uint AllocateId()
    {
        for (var id = unchecked(_lastId + 1); ; id = unchecked(id + 1))
        {
            if (id != 0 && !_connections.ContainsKey(id))
            {
                _lastId = id;
                return id;
            }
        }
    }
}
