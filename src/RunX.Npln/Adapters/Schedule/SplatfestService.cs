using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Toyohr.V1;
using RunX.Npln.Domain;

namespace RunX.Npln.Adapters;

/// <summary>
/// Служба nn.npln.toyohr.v1.FestService на время между фестивалями. В RunX нет сплатфеста: он требует набор данных
/// игры (BCAT) и ключи Nintendo, которых сервер не имеет и не возвращает. Поэтому расписание отвечает заполнителем,
/// запись команды отклоняется, а запись, результат и ключ отсутствуют.
/// </summary>
public sealed class SplatfestService(TimeProvider clock, ILogger<SplatfestService> logger) : FestService.FestServiceBase
{
    /// <summary>Расписание-заполнитель: открытие в будущем, поэтому состояние фестиваля остаётся «нет фестиваля», и экран холла на месте.</summary>
    public override Task<SelectFestScheduleResponse> SelectFestSchedule(SelectFestScheduleRequest request, ServerCallContext context)
    {
        var tenant = NplnCalls.From(context).TenantResourceName;
        var times = IdleFestTimetable.StartingAfter(clock.GetUtcNow());
        var open = Timestamp.FromDateTimeOffset(times.Open);
        var schedule = new FestSchedule
        {
            Name = ScheduleResourceNames.FestSchedule(tenant, IdleFestTimetable.FestId),
            Fest = ScheduleResourceNames.Fest(tenant, IdleFestTimetable.FestId),
            FestRegions = { IdleFestTimetable.Regions },
            Target = ScheduleResourceNames.TargetId(request.Target),
            Timetable = new FestTimetable
            {
                OpenTime = open,
                StartTime = Timestamp.FromDateTimeOffset(times.Start),
                MidTime = Timestamp.FromDateTimeOffset(times.Mid),
                EndTime = Timestamp.FromDateTimeOffset(times.End),
                CloseTime = Timestamp.FromDateTimeOffset(times.Close),
            },
        };
        foreach (var region in IdleFestTimetable.Regions)
        {
            schedule.FestPublishments[region] = new FestPublishment { StartTime = open, EndTime = Timestamp.FromDateTimeOffset(times.Close) };
        }

        logger.LogInformation("SelectFestSchedule: заполнитель между фестивалями");
        return Task.FromResult(new SelectFestScheduleResponse { Schedule = schedule });
    }

    /// <summary>Новости фестиваля: между фестивалями их нет, игра принимает пустой список.</summary>
    public override Task<SelectFestBreakingNewsResponse> SelectFestBreakingNews(SelectFestBreakingNewsRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        logger.LogInformation("SelectFestBreakingNews: 0 новостей");
        return Task.FromResult(new SelectFestBreakingNewsResponse());
    }

    /// <summary>Запись в команду: фестиваль не идёт, поэтому отказ по состоянию, как у настоящего сервера между фестивалями.</summary>
    public override Task<FestEntry> CreateFestEntry(CreateFestEntryRequest request, ServerCallContext context)
    {
        _ = NplnCalls.From(context);
        logger.LogWarning("CreateFestEntry: фестиваль не идёт, отказ FailedPrecondition");
        throw ScheduleErrors.FailedPrecondition("no Splatfest is running");
    }

    /// <summary>Запись игрока в команде отсутствует: NOT_FOUND после заголовков, подробность NotFoundGeneric.</summary>
    public override Task<FestEntry> GetFestEntry(GetFestEntryRequest request, ServerCallContext context) =>
        throw Missing("FestEntry", request.Name, context);

    /// <summary>Результат фестиваля отсутствует.</summary>
    public override Task<FestResult> GetFestResult(GetFestResultRequest request, ServerCallContext context) =>
        throw Missing("FestResult", request.Name, context);

    /// <summary>
    /// Ключ расшифровки это ключ Nintendo для набора данных игры. Сервер его никогда не возвращает:
    /// без ключа ресурс считается отсутствующим.
    /// </summary>
    public override Task<FestDecryptionKey> GetFestDecryptionKey(GetFestDecryptionKeyRequest request, ServerCallContext context) =>
        throw Missing("FestDecryptionKey", request.Name, context);

    private RpcException Missing(string kind, string name, ServerCallContext context)
    {
        _ = NplnCalls.From(context);
        logger.LogWarning("{Kind}: ресурс отсутствует, ответ NotFound", kind);
        return NplnErrors.NotFound(kind, name);
    }
}
