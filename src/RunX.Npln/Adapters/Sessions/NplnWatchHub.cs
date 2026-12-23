using RunX.Npln.Domain.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>Реестр открытых потоков KeepUserSession: рассылает изменения документов и пробуждения по комнатам.</summary>
public sealed class NplnWatchHub
{
    private readonly object _gate = new();
    private readonly List<NplnWatchSubscription> _subscriptions = [];

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _subscriptions.Count;
            }
        }
    }

    public void Add(NplnWatchSubscription subscription)
    {
        lock (_gate)
        {
            _subscriptions.Add(subscription);
        }
    }

    public void Remove(NplnWatchSubscription subscription)
    {
        lock (_gate)
        {
            _subscriptions.Remove(subscription);
        }
    }

    /// <summary>Изменение документа всем наблюдателям комнаты.</summary>
    public void Publish(NplnSessionEvent change)
    {
        if (change.DocumentName is null)
        {
            return;
        }

        foreach (var subscription in InRoom(change.RoomId))
        {
            subscription.Offer(change.DocumentName, change);
        }
    }

    /// <summary>Комната изменилась: наблюдатели перечитывают свои документы.</summary>
    public void Wake(string roomId)
    {
        foreach (var subscription in InRoom(roomId))
        {
            subscription.Post(NplnWatchSignal.Wake);
        }
    }

    private NplnWatchSubscription[] InRoom(string roomId)
    {
        lock (_gate)
        {
            return _subscriptions.Where(subscription => subscription.RoomId == roomId).ToArray();
        }
    }
}
