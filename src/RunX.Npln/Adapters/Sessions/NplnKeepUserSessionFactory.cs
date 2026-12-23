using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Gamesync.V1;
using RunX.Npln.Domain.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>Собирает поток KeepUserSession из зависимостей службы: методу службы gRPC передаются потоки запроса и ответа.</summary>
public sealed class NplnKeepUserSessionFactory(
    NplnWatchHub hub,
    NplnSessionRunner runner,
    NplnSessionTokenIssuer tokens,
    NplnSessionsOptions options,
    TimeProvider clock,
    ILogger<NplnKeepUserSessionStream> logger)
{
    public Task RunAsync(
        IAsyncStreamReader<KeepUserSessionRequest> requests,
        IServerStreamWriter<KeepUserSessionResponse> responses,
        ServerCallContext context) =>
        new NplnKeepUserSessionStream(requests, responses, context, hub, runner, tokens, options, clock, logger).RunAsync();
}
