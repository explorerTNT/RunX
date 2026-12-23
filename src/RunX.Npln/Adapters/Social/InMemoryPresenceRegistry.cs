using Nn.Npln.Common;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Присутствие в памяти процесса. Игрок в сети, пока открыт хотя бы один его поток KeepAlive:
/// закрытие последнего потока снимает присутствие и опубликованные атрибуты. Считать игрока в сети
/// без потока нельзя: неверный ONLINE отправляет друга в комнату, куда не войти.
/// </summary>
public sealed class InMemoryPresenceRegistry : IPresenceRegistry
{
    private readonly object _gate = new();
    private readonly Dictionary<string, int> _connections = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, Value>> _attributes = new(StringComparer.Ordinal);
    private readonly HashSet<NplnChangeSignal> _watchers = [];

    /// <inheritdoc />
    public IDisposable Enter(string userName)
    {
        bool arrived;
        lock (_gate)
        {
            _connections[userName] = _connections.GetValueOrDefault(userName) + 1;
            arrived = !_attributes.ContainsKey(userName);
            if (arrived)
            {
                _attributes[userName] = new Dictionary<string, Value>(StringComparer.Ordinal);
            }
        }

        if (arrived)
        {
            Notify();
        }

        return new NplnRelease(() => Leave(userName));
    }

    /// <inheritdoc />
    public void Publish(string userName, IEnumerable<KeyValuePair<string, Value>> attributes)
    {
        var published = 0;
        lock (_gate)
        {
            if (!_attributes.TryGetValue(userName, out var known))
            {
                return;
            }

            foreach (var (key, value) in attributes)
            {
                if (value is not null)
                {
                    known[key] = value.Clone();
                    published++;
                }
            }
        }

        if (published > 0)
        {
            Notify();
        }
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, Value>? Lookup(string userName)
    {
        lock (_gate)
        {
            if (!_attributes.TryGetValue(userName, out var known))
            {
                return null;
            }

            return known.ToDictionary(pair => pair.Key, pair => pair.Value.Clone(), StringComparer.Ordinal);
        }
    }

    /// <inheritdoc />
    public INplnChangeSignal Watch()
    {
        NplnChangeSignal? signal = null;
        signal = new NplnChangeSignal(() => Forget(signal!));
        lock (_gate)
        {
            _watchers.Add(signal);
        }

        return signal;
    }

    private void Forget(NplnChangeSignal signal)
    {
        lock (_gate)
        {
            _watchers.Remove(signal);
        }
    }

    private void Leave(string userName)
    {
        bool left;
        lock (_gate)
        {
            var remaining = _connections.GetValueOrDefault(userName) - 1;
            left = remaining <= 0;
            if (left)
            {
                _connections.Remove(userName);
                _attributes.Remove(userName);
            }
            else
            {
                _connections[userName] = remaining;
            }
        }

        if (left)
        {
            Notify();
        }
    }

    private void Notify()
    {
        NplnChangeSignal[] watchers;
        lock (_gate)
        {
            watchers = [.. _watchers];
        }

        foreach (var watcher in watchers)
        {
            watcher.Raise();
        }
    }
}
