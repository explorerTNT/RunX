using RunX.Npln.Domain;

namespace RunX.Npln.Ports;

/// <summary>Общие счётчики сезонов: сумма по всем игрокам и число внесших вклад.</summary>
public interface IGlobalCounterStore
{
    /// <summary>Прибавляет вклад к счётчику сезона и запоминает игроков.</summary>
    void Add(string season, long delta, IReadOnlyCollection<string> holders, DateTimeOffset at);

    /// <summary>Счётчик сезона или null, если в него никто не вносил вклад.</summary>
    CounterSeason? Find(string season);
}
