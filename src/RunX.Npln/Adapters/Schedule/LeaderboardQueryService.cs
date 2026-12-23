using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Leaderboard.V1;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Служба nn.npln.leaderboard.v1.LeaderboardService: таблицы лидеров Big Run, Eggstra Work и событий Лиги.
/// Результаты в них приходят из итогов матчей через порт IVerdictRecorder.
/// </summary>
public sealed class LeaderboardQueryService(
    INplnUserRegistry registry,
    ILeaderboardStore boards,
    TimeProvider clock,
    ILogger<LeaderboardQueryService> logger) : LeaderboardService.LeaderboardServiceBase
{
    public override Task<BrowseLeaderboardResponse> BrowseLeaderboard(BrowseLeaderboardRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var response = new BrowseLeaderboardResponse();
        var chart = ScheduleResourceNames.WithoutTenant(request.Name);
        if (chart.Length == 0)
        {
            logger.LogWarning("BrowseLeaderboard: имя таблицы не названо, ответ пуст");
            return Task.FromResult(response);
        }

        var ordered = boards.Best(chart);
        var ranked = LeaderboardRanking.Rank(ordered);
        // Условие одно из трёх: окно вокруг игрока точнее, чем страница с начала, поэтому смотрится первым.
        var condition = request.Around ?? request.Top ?? request.Range;
        var aroundUser = request.Around?.Holder is { Length: > 0 } holder ? NplnNames.LastSegment(holder) : null;
        var (offset, count) = LeaderboardRanking.Page(ordered, condition?.Limit, condition?.Offset, aroundUser);
        for (var i = offset; i >= 0 && i < offset + count; i++)
        {
            response.RankScores.Add(Row(call.TenantResourceName, chart, ranked[i], ranked.Count));
        }

        logger.LogInformation("BrowseLeaderboard: {Count} строк из {Total}", response.RankScores.Count, ranked.Count);
        return Task.FromResult(response);
    }

    public override Task<RetrieveQuantileScoresResponse> RetrieveQuantileScores(RetrieveQuantileScoresRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var response = new RetrieveQuantileScoresResponse();
        var chart = ScheduleResourceNames.WithoutTenant(request.Name);
        if (chart.Length == 0)
        {
            logger.LogWarning("RetrieveQuantileScores: имя таблицы не названо, ответ пуст");
            return Task.FromResult(response);
        }

        var ordered = boards.Best(chart);
        var now = Timestamp.FromDateTimeOffset(clock.GetUtcNow());
        for (var i = 0; i < request.Quantiles.Count; i++)
        {
            var quantile = request.Quantiles[i];
            response.QuantileScores.Add(new QuantileScore
            {
                Name = quantile.Name.Length > 0 ? quantile.Name : ScheduleResourceNames.Quantile(call.TenantResourceName, chart, i),
                Quantile = quantile.Quantile,
                Score = LeaderboardRanking.ScoreAtQuantile(ordered, quantile.Quantile),
                UpdateTime = now,
            });
        }

        logger.LogInformation("RetrieveQuantileScores: {Count} квантилей", response.QuantileScores.Count);
        return Task.FromResult(response);
    }

    /// <summary>Строка таблицы: игрок, результат, места и общий размер таблицы.</summary>
    private RankScore Row(string tenant, string chart, RankedEntry entry, int total)
    {
        var userName = entry.Entry.UserName;
        return new RankScore
        {
            Name = ScheduleResourceNames.RankScore(tenant, chart, userName),
            Holders =
            {
                new Holder
                {
                    Name = ScheduleResourceNames.Holder(tenant, userName),
                    User = ScheduleResourceNames.User(tenant, userName),
                    ShortId = registry.ShortId(userName),
                    Nickname = registry.FindByUserName(userName)?.Nickname ?? string.Empty,
                },
            },
            Chart = ScheduleResourceNames.Chart(tenant, chart),
            Season = ScheduleResourceNames.Chart(tenant, chart),
            Score = entry.Entry.Score,
            CreateTime = Timestamp.FromDateTimeOffset(entry.Entry.CreatedAt),
            UpdateTime = Timestamp.FromDateTimeOffset(entry.Entry.UpdatedAt),
            RecordTime = Timestamp.FromDateTimeOffset(entry.Entry.UpdatedAt),
            Rank = entry.Rank,
            TiedRank = entry.TiedRank,
            TotalCount = total,
        };
    }
}
