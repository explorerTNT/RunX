using System.Threading.Channels;
using RunX.Npln.Domain.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Очередь одного потока KeepUserSession. Цели наблюдения меняются только потоком, а события
/// приходят из других запросов, поэтому доступ к целям под замком, а очередь неблокирующая:
/// не поместившийся сигнал помечает подписку отставшей, и поток отвечает Unavailable.
/// </summary>
public sealed class NplnWatchSubscription(string roomId, string userSessionId, int capacity)
{
    private readonly object _gate = new();
    private readonly Dictionary<string, NplnWatchTarget> _targets = new(StringComparer.Ordinal);
    private readonly Channel<NplnWatchSignal> _signals = Channel.CreateBounded<NplnWatchSignal>(
        new BoundedChannelOptions(capacity) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });
    private int _overflowed;

    public string RoomId { get; } = roomId;

    public string UserSessionId { get; } = userSessionId;

    public ChannelReader<NplnWatchSignal> Signals => _signals.Reader;

    public bool Overflowed => Volatile.Read(ref _overflowed) != 0;

    public void Watch(NplnWatchTarget target)
    {
        lock (_gate)
        {
            _targets[target.Id] = target;
        }
    }

    public void Forget(string targetId)
    {
        lock (_gate)
        {
            _targets.Remove(targetId);
        }
    }

    public IReadOnlyList<NplnWatchTarget> Targets()
    {
        lock (_gate)
        {
            return _targets.Values.ToArray();
        }
    }

    /// <summary>Изменившийся документ уходит в очередь по сигналу на каждую наблюдающую его цель.</summary>
    public void Offer(string documentName, NplnSessionEvent change)
    {
        foreach (var targetId in Watching(documentName))
        {
            Post(new NplnWatchSignal(NplnWatchSignal.Kinds.Document, targetId, Event: change));
        }
    }

    public void Post(NplnWatchSignal signal)
    {
        if (!_signals.Writer.TryWrite(signal))
        {
            Interlocked.Exchange(ref _overflowed, 1);
        }
    }

    private string[] Watching(string documentName)
    {
        lock (_gate)
        {
            return _targets.Values.Where(target => target.Watches(documentName)).Select(target => target.Id).ToArray();
        }
    }
}
