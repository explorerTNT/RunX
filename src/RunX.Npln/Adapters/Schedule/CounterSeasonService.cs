using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Globalcounter.V1;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Служба nn.npln.globalcounter.v1.GlobalCounterService: общие счётчики сезонов, например сумма золотых икринок
/// Big Run по всем игрокам. Счётчики пополняются из итогов матчей через порт IVerdictRecorder.
/// </summary>
public sealed class CounterSeasonService(IGlobalCounterStore counters, TimeProvider clock, ILogger<CounterSeasonService> logger) : GlobalCounterService.GlobalCounterServiceBase
{
    /// <summary>Счётчик, в который ещё никто не внёс вклад, открыт от вчерашнего дня на неделю вперёд.</summary>
    public static readonly TimeSpan EmptySeasonBefore = TimeSpan.FromHours(24);

    public static readonly TimeSpan EmptySeasonLength = TimeSpan.FromDays(7);

    public override Task<Season> GetSeason(GetSeasonRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var season = ScheduleResourceNames.WithoutTenant(request.Name);
        if (season.Length == 0)
        {
            throw ScheduleErrors.InvalidArgument("missing counter season name");
        }

        var now = clock.GetUtcNow();
        var recorded = counters.Find(season);
        var response = new Season
        {
            Name = ScheduleResourceNames.Season(call.TenantResourceName, season),
            Count = recorded?.Count ?? 0,
            HolderCount = recorded?.Holders.Count ?? 0,
            StartTime = Timestamp.FromDateTimeOffset(recorded?.StartTime ?? now - EmptySeasonBefore),
            EndTime = Timestamp.FromDateTimeOffset(recorded?.EndTime ?? now + EmptySeasonLength),
            Field8 = true,
            Field9 = false,
        };
        logger.LogInformation("GetSeason: счётчик {Count}, внесших вклад {Holders}", response.Count, response.HolderCount);
        return Task.FromResult(response);
    }
}
