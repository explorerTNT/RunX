using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>Общие счётчики в памяти процесса на время проверки консоли.</summary>
public sealed class InMemoryGlobalCounterStore : IGlobalCounterStore
{
    private static readonly TimeSpan SeasonLength = TimeSpan.FromDays(30);

    private readonly object _gate = new();

    private readonly Dictionary<string, CounterSeason> _seasons = new(StringComparer.Ordinal);

    public void Add(string season, long delta, IReadOnlyCollection<string> holders, DateTimeOffset at)
    {
        if (season.Length == 0 || delta <= 0)
        {
            return;
        }

        lock (_gate)
        {
            if (!_seasons.TryGetValue(season, out var current))
            {
                current = new CounterSeason(season, 0, new HashSet<string>(StringComparer.Ordinal), at, at + SeasonLength);
            }

            var names = new HashSet<string>(current.Holders, StringComparer.Ordinal);
            foreach (var holder in holders)
            {
                if (holder.Length > 0)
                {
                    names.Add(holder);
                }
            }

            _seasons[season] = current with { Count = current.Count + delta, Holders = names };
        }
    }

    public CounterSeason? Find(string season)
    {
        lock (_gate)
        {
            return _seasons.TryGetValue(season, out var current) ? current : null;
        }
    }
}
