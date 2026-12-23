using RunX.Npln.Domain;

namespace RunX.Npln.Adapters;

/// <summary>Источники маркеров потока лобби: каждый выданный маркер строго больше всех предыдущих.</summary>
public sealed class LobbyMessageCursor(TimeProvider clock)
{
    private readonly object _gate = new();
    private NplnMessageCursor _current = NplnMessageCursor.Start;

    /// <summary>Следующий маркер вида {"v":1,"t":"<мс>-<n>"}.</summary>
    public string Next()
    {
        lock (_gate)
        {
            _current = _current.Next(clock.GetUtcNow().ToUnixTimeMilliseconds());
            return _current.Text;
        }
    }
}
