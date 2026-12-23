using Grpc.Core;
using Grpc.Core.Interceptors;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using RunX.Npln.Domain;

namespace RunX.Npln.Adapters;

/// <summary>
/// Общая часть всех вызовов NPLN: проверка метаданных, сведения о вызывающем игроке, заголовок ответа
/// и журнал. Заголовок npln-grpc-type игра читает из каждого ответа настоящего сервера, и он же
/// отправляет заголовки до статуса: игра ждёт заголовки раньше ответа «не найдено».
/// </summary>
public sealed class NplnRpcInterceptor(NplnTenant tenant, NplnTokenIssuer tokens, TimeProvider clock, ILogger<NplnRpcInterceptor> logger) : Interceptor
{
    public const string TypeHeader = "npln-grpc-type";

    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(TRequest request, ServerCallContext context, UnaryServerMethod<TRequest, TResponse> continuation) =>
        await HandleAsync(context, "Unary", () => continuation(request, context)).ConfigureAwait(false);

    public override async Task<TResponse> ClientStreamingServerHandler<TRequest, TResponse>(IAsyncStreamReader<TRequest> requestStream, ServerCallContext context, ClientStreamingServerMethod<TRequest, TResponse> continuation) =>
        await HandleAsync(context, "ClientStreaming", () => continuation(requestStream, context)).ConfigureAwait(false);

    public override async Task ServerStreamingServerHandler<TRequest, TResponse>(TRequest request, IServerStreamWriter<TResponse> responseStream, ServerCallContext context, ServerStreamingServerMethod<TRequest, TResponse> continuation) =>
        await HandleAsync(context, "ServerStreaming", async () =>
        {
            await continuation(request, responseStream, context).ConfigureAwait(false);
            return 0;
        }).ConfigureAwait(false);

    public override async Task DuplexStreamingServerHandler<TRequest, TResponse>(IAsyncStreamReader<TRequest> requestStream, IServerStreamWriter<TResponse> responseStream, ServerCallContext context, DuplexStreamingServerMethod<TRequest, TResponse> continuation) =>
        await HandleAsync(context, "BidirectionalStreaming", async () =>
        {
            await continuation(requestStream, responseStream, context).ConfigureAwait(false);
            return 0;
        }).ConfigureAwait(false);

    private async Task<T> HandleAsync<T>(ServerCallContext context, string kind, Func<Task<T>> continuation)
    {
        await BeginAsync(context, kind).ConfigureAwait(false);
        var started = clock.GetTimestamp();
        try
        {
            var response = await continuation().ConfigureAwait(false);
            logger.LogInformation("NPLN {Method} ({Kind}): готово за {Elapsed} мс", context.Method, kind, clock.GetElapsedTime(started).TotalMilliseconds);
            return response;
        }
        catch (RpcException exception)
        {
            logger.LogWarning("NPLN {Method} ({Kind}): отказ {Status} за {Elapsed} мс", context.Method, kind, exception.StatusCode, clock.GetElapsedTime(started).TotalMilliseconds);
            throw;
        }
    }

    private async Task BeginAsync(ServerCallContext context, string kind)
    {
        var headers = context.RequestHeaders;
        var tenantId = headers.GetValue("npln-tenant-id");
        if (!string.Equals(tenantId, tenant.Id, StringComparison.OrdinalIgnoreCase))
        {
            throw NplnErrors.Unimplemented(context.Method);
        }

        var call = ReadCaller(headers, tenant);
        if (call is not null)
        {
            context.GetHttpContext()?.Items.Add(NplnCalls.CallItemKey, call);
        }

        await context.WriteResponseHeadersAsync(new Metadata { { TypeHeader, kind } }).ConfigureAwait(false);
    }

    private NplnCall? ReadCaller(Metadata headers, NplnTenant tenant)
    {
        var authorization = headers.GetValue("authorization")?.Trim();
        if (authorization is null)
        {
            return null;
        }

        const string bearer = "bearer ";
        if (!authorization.StartsWith(bearer, StringComparison.OrdinalIgnoreCase)
            || !tokens.TryVerify(authorization[bearer.Length..].Trim(), out var token)
            || token is null)
        {
            return new NplnCall(tenant.ResourceName, null, null, NewTraceId());
        }

        return new NplnCall(tenant.ResourceName, token.Subject, token.Claims.ExternalId, NewTraceId());
    }

    private static string NewTraceId() => Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
}
