using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Common;
using Nn.Npln.Toyohr.V1;
using RunX.Npln.Domain;

namespace RunX.Npln.Adapters;

/// <summary>
/// Служба nn.npln.toyohr.v1.Schedule: пять видов расписания из одной ротации. Игра читает их как один набор,
/// поэтому каждый ответ строится по одному снимку ротации и называет общий идентификатор набора.
/// </summary>
public sealed class ScheduleService(RotationKeeper keeper, TimeProvider clock, ILogger<ScheduleService> logger) : Schedule.ScheduleBase
{
    /// <summary>Кооперативу нужны текущая смена и две следующие: берётся трое суток.</summary>
    public static readonly TimeSpan CoopAhead = TimeSpan.FromDays(3);

    /// <summary>Список кооператива не длиннее десяти смен.</summary>
    public const int MaxCoopSchedules = 10;

    /// <summary>Игра хранит не более двух расписаний Лиги.</summary>
    public const int MaxLeagueSchedules = 2;

    private const long GameReleaseSeconds = 631152000L;

    private const long MaxTimestampSeconds = 253402300799L;

    public override Task<SelectVsSchedulesResponse> SelectVsSchedules(SelectVsSchedulesRequest request, ServerCallContext context)
    {
        var target = ScheduleResourceNames.Target(Tenant(context), request.Target);
        var response = new SelectVsSchedulesResponse();
        if (keeper.Current is { } rotation)
        {
            // Список начинается слотом раньше настоящего и не длиннее того, что игра хранит.
            foreach (var slot in rotation.VsSlotsFrom(Moment(request.CurrentTime), RotationTables.MaxVsSchedules))
            {
                response.Schedules.Add(ScheduleMessages.VsSlot(slot, target, rotation.SetId));
            }
        }
        else
        {
            logger.LogWarning("SelectVsSchedules: ротация не построена, ответ пуст");
        }

        response.Etag = ScheduleEtags.Of(response);
        logger.LogInformation("SelectVsSchedules: {Count} расписаний", response.Schedules.Count);
        return Task.FromResult(response);
    }

    public override Task<SelectVsParamsResponse> SelectVsParams(SelectVsParamsRequest request, ServerCallContext context)
    {
        var now = Moment(request.CurrentTime);
        var rotation = keeper.Current;
        // Параметры считаются видом расписания: их метки времени стоят на базе ротации, в начале текущего слота.
        var stamp = rotation?.VsSlotAt(now)?.Window.Start ?? now;
        var response = new SelectVsParamsResponse
        {
            Params = new VsParams
            {
                Name = ScheduleResourceNames.VsParams(ScheduleResourceNames.Target(Tenant(context), request.Target)),
                Timestamp1 = Timestamp.FromDateTimeOffset(stamp),
                Timestamp2 = Timestamp.FromDateTimeOffset(stamp),
                Attributes = new MapValue(),
                ParamsSetId = rotation?.SetId ?? string.Empty,
            },
        };
        response.Etag = ScheduleEtags.Of(response);
        logger.LogInformation("SelectVsParams: готово");
        return Task.FromResult(response);
    }

    public override Task<SelectCoopSchedulesResponse> SelectCoopSchedules(SelectCoopSchedulesRequest request, ServerCallContext context)
    {
        var target = ScheduleResourceNames.Target(Tenant(context), request.Target);
        var response = new SelectCoopSchedulesResponse();
        if (keeper.Current is { } rotation)
        {
            foreach (var shift in rotation.CoopShiftsFrom(Moment(request.CurrentTime), CoopAhead, MaxCoopSchedules))
            {
                response.Schedules.Add(ScheduleMessages.CoopShift(shift, target, rotation.SetId));
            }
        }
        else
        {
            logger.LogWarning("SelectCoopSchedules: ротация не построена, ответ пуст");
        }

        response.Etag = ScheduleEtags.Of(response);
        logger.LogInformation("SelectCoopSchedules: {Count} смен", response.Schedules.Count);
        return Task.FromResult(response);
    }

    public override Task<SelectSeasonSchedulesResponse> SelectSeasonSchedules(SelectSeasonSchedulesRequest request, ServerCallContext context)
    {
        var tenant = Tenant(context);
        var response = new SelectSeasonSchedulesResponse();
        if (keeper.Current is { } rotation && rotation.SeasonAt(Moment(request.CurrentTime)) is { } season)
        {
            // Игра смотрит на последнюю запись списка: она обязана покрывать настоящий момент, поэтому будущего сезона в списке нет.
            response.Schedules.Add(new SeasonSchedule
            {
                Name = ScheduleResourceNames.SeasonSchedule(tenant, season),
                Field2 = season.SeasonId,
                StartTime = Timestamp.FromDateTimeOffset(season.Window.Start),
                EndTime = Timestamp.FromDateTimeOffset(season.Window.End),
                ScheduleSetId = rotation.SetId,
            });
        }
        else
        {
            logger.LogWarning("SelectSeasonSchedules: сезон, покрывающий момент запроса, не найден, ответ пуст");
        }

        response.Etag = ScheduleEtags.Of(response);
        logger.LogInformation("SelectSeasonSchedules: {Count} сезонов", response.Schedules.Count);
        return Task.FromResult(response);
    }

    public override Task<SelectLeagueSchedulesResponse> SelectLeagueSchedules(SelectLeagueSchedulesRequest request, ServerCallContext context)
    {
        var target = ScheduleResourceNames.Target(Tenant(context), request.Target);
        var response = new SelectLeagueSchedulesResponse();
        // Вызовов может не быть: пустой список игра принимает. Одновременно идёт не более одного события.
        if (keeper.Current is { } rotation)
        {
            foreach (var entry in rotation.LeagueEventsAfter(Moment(request.CurrentTime), MaxLeagueSchedules))
            {
                response.Schedules.Add(ScheduleMessages.LeagueEvent(entry, target, rotation.SetId));
            }
        }

        logger.LogInformation("SelectLeagueSchedules: {Count} событий", response.Schedules.Count);
        return Task.FromResult(response);
    }

    /// <summary>Тенант вызова. Вызовы расписания идут после входа, но токена не требуют: отказом входа можно потерять весь набор.</summary>
    private static string Tenant(ServerCallContext context) => NplnCalls.From(context).TenantResourceName;

    /// <summary>Момент запроса: время игры, если оно разумно, иначе время сервера.</summary>
    private DateTimeOffset Moment(Timestamp? requested)
    {
        // Время раньше выхода игры значит, что поле не заполнено или часы консоли не выставлены.
        return requested is not null && requested.Seconds is >= GameReleaseSeconds and <= MaxTimestampSeconds
            ? DateTimeOffset.FromUnixTimeSeconds(requested.Seconds)
            : clock.GetUtcNow();
    }
}
