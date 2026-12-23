using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>Таблицы лидеров в памяти процесса на время проверки консоли.</summary>
public sealed class InMemoryLeaderboardStore : ILeaderboardStore
{
    private readonly object _gate = new();

    private readonly Dictionary<string, Dictionary<string, LeaderboardEntry>> _charts = new(StringComparer.Ordinal);

    public bool Improve(string chart, string userName, long score, DateTimeOffset at)
    {
        if (chart.Length == 0 || userName.Length == 0 || score <= 0)
        {
            return false;
        }

        lock (_gate)
        {
            if (!_charts.TryGetValue(chart, out var entries))
            {
                entries = new Dictionary<string, LeaderboardEntry>(StringComparer.Ordinal);
                _charts[chart] = entries;
            }

            if (entries.TryGetValue(userName, out var current) && current.Score >= score)
            {
                return false;
            }

            entries[userName] = new LeaderboardEntry(userName, score, current?.CreatedAt ?? at, at);
            return true;
        }
    }

    public IReadOnlyList<LeaderboardEntry> Best(string chart)
    {
        lock (_gate)
        {
            return _charts.TryGetValue(chart, out var entries)
                ? entries.Values.OrderBy(entry => entry, LeaderboardOrder.Instance).ToArray()
                : Array.Empty<LeaderboardEntry>();
        }
    }
}
