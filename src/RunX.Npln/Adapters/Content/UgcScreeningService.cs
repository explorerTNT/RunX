using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>Служба nn.npln.ugcstore.v1.Screening: жалобы на пользовательский контент и адрес загрузки вложения.</summary>
public sealed class UgcScreeningService(NplnTenant tenant, INplnUgcStore ugc, UgcAttachmentLinks links, TimeProvider clock, ILogger<UgcScreeningService> logger)
    : Screening.ScreeningBase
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
                    NplnScreeningReport.Origin.Content,
                    report.Category,
                    report.Reason,
                    report.LanguageCode,
                    report.ScreeningTarget,
                    report.ScreeningTargetType,
                    0,
                    NplnValueCodec.ReadMap(report.Context),
                    created),
                context.CancellationToken).ConfigureAwait(false);
            logger.LogInformation("Ugcstore Screening CreateReport: жалоба на контент принята, причина {Reason} знаков", report.Reason.Length);
            return report;
        });
    }

    public override Task<IssueUploadUriResponse> IssueUploadUri(IssueUploadUriRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(() => links.IssueUploadAsync(request));
    }
}
