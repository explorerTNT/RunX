using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Toyohr.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Служба nn.npln.toyohr.v1.UserScreening: жалобы на игроков и снимки профиля для них.
/// Жалобы сохраняются для разбора и не попадают в журнал: причина и цель это текст игрока.
/// </summary>
public sealed class UserScreeningService(NplnTenant tenant, INplnDocumentStore documents, INplnUgcStore ugc, TimeProvider clock, ILogger<UserScreeningService> logger)
    : UserScreening.UserScreeningBase
{
    public override Task<Report> CreateReport(CreateReportRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var report = (request.Report ?? new Report()).Clone();
            if (report.CalculateSize() > NplnContentLimits.ReportBytes)
            {
                throw NplnContentException.InvalidArgument($"report exceeds {NplnContentLimits.ReportBytes} bytes");
            }

            var created = clock.GetUtcNow();
            report.Name = NplnContentNames.Report(tenant.ResourceName, Guid.NewGuid().ToString());
            report.CreateTime = NplnDocumentCodec.Stamp(created);
            await ugc.AddReportAsync(
                new NplnScreeningReport(
                    NplnScreeningReport.Origin.Player,
                    report.Category,
                    report.Reason,
                    report.LanguageCode,
                    report.ScreeningTarget,
                    report.ScreeningTargetType,
                    report.Weight,
                    NplnValueCodec.ReadMap(report.Context),
                    created),
                context.CancellationToken).ConfigureAwait(false);
            logger.LogInformation(
                "UserScreening CreateReport: жалоба на игрока принята, категория {Category}, причина {Reason} знаков",
                NplnLogLabels.Kind(report.ScreeningTargetType),
                report.Reason.Length);
            return report;
        });
    }

    /// <summary>
    /// Нарушений у игрока нет: нарушения проверяются раньше, на входе. Успешный ответ без сообщения
    /// игра превращает в нарушение с пустым именем и падает (2162-0001), поэтому ответ всегда NotFound:
    /// он приходит после заголовков (их отправил перехватчик), и вход продолжается.
    /// </summary>
    public override Task<GetViolationResponse> GetViolation(GetViolationRequest request, ServerCallContext context)
    {
        _ = NplnCalls.From(context);
        throw NplnErrors.NotFound("Violation", request.Name);
    }

    public override Task<SelectSnapshotResponse> SelectSnapshot(SelectSnapshotRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(async () =>
        {
            // current означает вызывающего; иначе снимок читается у названного игрока.
            var user = NplnContentNames.LastSegment(request.User);
            if (user.Length == 0 || user == "current")
            {
                user = NplnCalls.RequireUser(context).UserName!;
            }

            var prefix = NplnContentPaths.Screenings + user;
            var outcome = await documents.QueryAsync(new NplnQuery { Parent = prefix }, context.CancellationToken).ConfigureAwait(false);
            // Несколько снимков: берётся самый свежий, чтобы ответ не зависел от порядка хранения.
            var snapshot = outcome.Documents
                .OrderByDescending(document => document.Updated)
                .ThenByDescending(document => document.Path, StringComparer.Ordinal)
                .FirstOrDefault()
                ?? throw NplnContentException.NotFound("Snapshot", NplnContentNames.Snapshots(tenant.ResourceName, user));
            logger.LogInformation("UserScreening SelectSnapshot: снимок найден");
            return new SelectSnapshotResponse
            {
                Name = NplnContentNames.Snapshot(tenant.ResourceName, user, NplnContentNames.LastSegment(snapshot.Path)),
                StringValue = snapshot.Fields.Get("string_value").AsText(),
                Language = snapshot.Fields.Get("language").AsText(),
            };
        });
    }
}
