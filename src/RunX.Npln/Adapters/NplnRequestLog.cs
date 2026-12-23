using Grpc.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;

namespace RunX.Npln.Adapters;

/// <summary>
/// Журнал каждого gRPC-запроса, дошедшего до хоста: имя метода и итоговый статус gRPC.
/// Перехватчик видит только вызовы известных служб, а этот журнал показывает и обращения
/// к тому, чего на сервере ещё нет. Имена игроков, токены и содержимое запросов не записываются.
/// </summary>
public sealed class NplnRequestLog(RequestDelegate next, ILogger<NplnRequestLog> logger)
{
    private const string GrpcContentType = "application/grpc";

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var started = TimeProvider.System.GetTimestamp();
        try
        {
            await next(context).ConfigureAwait(false);
        }
        finally
        {
            if (IsGrpc(context.Request.ContentType))
            {
                var trailers = context.Features.Get<IHttpResponseTrailersFeature>()?.Trailers;
                var status = trailers is not null && trailers.TryGetValue("grpc-status", out var code) ? code.ToString() : "-";
                logger.LogInformation(
                    "NPLN {Method} {Path}: grpc-status {Status} за {Elapsed} мс",
                    context.Request.Method,
                    context.Request.Path,
                    status,
                    TimeProvider.System.GetElapsedTime(started).TotalMilliseconds);
            }
        }
    }

    private static bool IsGrpc(string? contentType) =>
        contentType is not null && contentType.StartsWith(GrpcContentType, StringComparison.OrdinalIgnoreCase);
}
