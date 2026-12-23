using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Nn.Npln.Gamesync.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Обмен токена сессии (matchmaking id token) на токен доступа к службе сессий. Токен принимает
/// только этот сервер: чужая подпись или истёкший срок получают отказ входа.
/// </summary>
public sealed class NplnGamesyncTokenCommands(NplnSessionRunner runner, NplnSessionTokenIssuer tokens, NplnSessionPolicy policy, TimeProvider clock)
{
    public async Task<IssueTokenResponse> IssueAsync(IssueTokenRequest request, ServerCallContext context)
    {
        _ = NplnCalls.From(context);
        var credential = Read(request.MatchmakingIdToken);
        var accessToken = await runner.RunAsync(state =>
        {
            var (room, connection) = state.Documents.Connect(credential, request.UserSession);
            return state.SessionToken(room, connection, connection.UserSessionId);
        }).ConfigureAwait(false);
        return new IssueTokenResponse { Token = Token(request.UserSession, accessToken) };
    }

    /// <summary>Обновление продлевает тот же допуск: заявки прежнего токена с новым сроком.</summary>
    public Task<RefreshTokenResponse> RefreshAsync(RefreshTokenRequest request, ServerCallContext context)
    {
        _ = NplnCalls.From(context);
        var now = clock.GetUtcNow();
        var credential = Read(request.RefreshToken) with
        {
            ExpiresAtUnixSeconds = now.Add(policy.SessionTokenLifetime).ToUnixTimeSeconds(),
            IssuedAtUnixSeconds = now.ToUnixTimeSeconds(),
        };
        return Task.FromResult(new RefreshTokenResponse { Token = Token(request.UserSession, tokens.Issue(credential)) });
    }

    private NplnSessionCredential Read(string? token) =>
        tokens.ReadSession(token, clock.GetUtcNow())
            ?? throw NplnErrors.Unauthenticated("the matchmaking id token is not recognised");

    private Token Token(string userSession, string accessToken) => new()
    {
        UserSession = userSession,
        AccessToken = accessToken,
        RefreshToken = accessToken,
        Ttl = Duration.FromTimeSpan(policy.SessionTokenLifetime),
    };
}
