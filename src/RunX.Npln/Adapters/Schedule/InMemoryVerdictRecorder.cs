using Microsoft.Extensions.Logging;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Приём итогов матча в памяти: кооперативная смена пополняет таблицу этой смены, Big Run ещё и общий счётчик,
/// событие Лиги пополняет таблицу события. Повтор того же итога (по идентификатору запроса) не считается дважды.
/// </summary>
public sealed class InMemoryVerdictRecorder(
    ILeaderboardStore boards,
    IGlobalCounterStore counters,
    TimeProvider clock,
    ILogger<InMemoryVerdictRecorder> logger) : IVerdictRecorder
{
    private const int RememberedVerdicts = 4096;

    private readonly object _gate = new();

    private readonly Queue<string> _recent = new();

    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);

    public Task RecordAsync(RecordedVerdict? verdict, CancellationToken cancellationToken)
    {
        if (verdict is null || !Remember(verdict.RequestId) || verdict.Players.Count == 0)
        {
            return Task.CompletedTask;
        }

        var now = clock.GetUtcNow();
        var charts = 0;
        var changed = 0;
        if (verdict.GoldenEggs > 0 && ResultCharts.Coop(verdict.CoopMode, verdict.ShiftId) is { } coop)
        {
            charts++;
            changed += Improve(coop, verdict.Players, verdict.GoldenEggs, now);
        }

        if (verdict.TeamScore > 0 && ResultCharts.League(verdict.LeaguePartId) is { } league)
        {
            charts++;
            changed += Improve(league, verdict.Players, verdict.TeamScore, now);
        }

        if (verdict.GoldenEggs > 0 && ResultCharts.BigRunCounter(verdict.CoopMode, verdict.ShiftId) is { } counter)
        {
            counters.Add(counter, verdict.GoldenEggs, verdict.Players, now);
        }

        logger.LogInformation("Итог матча принят: игроков {Players}, таблиц {Charts}, изменено строк {Changed}", verdict.Players.Count, charts, changed);
        return Task.CompletedTask;
    }

    private int Improve(string chart, IReadOnlyList<string> players, long score, DateTimeOffset at)
    {
        var changed = 0;
        foreach (var player in players)
        {
            if (boards.Improve(chart, player, score, at))
            {
                changed++;
            }
        }

        return changed;
    }

    private bool Remember(string requestId)
    {
        lock (_gate)
        {
            if (!_seen.Add(requestId))
            {
                return false;
            }

            _recent.Enqueue(requestId);
            while (_recent.Count > RememberedVerdicts)
            {
                _seen.Remove(_recent.Dequeue());
            }

            return true;
        }
    }
}
