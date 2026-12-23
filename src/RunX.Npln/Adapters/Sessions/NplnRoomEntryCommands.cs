using Grpc.Core;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Sessions;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Вход в комнату и её синхронизация. Только хост меняет форму комнаты и публикует свой адрес;
/// поиск видит публичные доступные комнаты и комнаты самого игрока и его друзей.
/// </summary>
public sealed class NplnRoomEntryCommands(NplnSessionRunner runner, INplnPlayerDirectory directory)
{
    public async Task<QueryGameSessionsResponse> QueryAsync(QueryGameSessionsRequest request, ServerCallContext context)
    {
        var call = NplnCalls.From(context);
        HashSet<string>? wanted = null;
        if (request.Users.Count > 0)
        {
            // Чужие частные комнаты поиском не найти: только свои и друзей.
            call = NplnCalls.RequireUser(context);
            var allowed = new HashSet<string>(StringComparer.Ordinal) { call.UserName! };
            foreach (var friend in await directory.ListFriendsAsync(call.UserName!, context.CancellationToken).ConfigureAwait(false))
            {
                allowed.Add(friend.UserName);
            }

            wanted = request.Users
                .Select(user => NplnSessionNames.UserOf(user))
                .Select(userName => userName.Length == 0 ? call.UserName! : userName)
                .Where(allowed.Contains)
                .ToHashSet(StringComparer.Ordinal);
        }

        return await runner.RunAsync(state => state.Rooms.Query(request, wanted, call.UserName)).ConfigureAwait(false);
    }

    public Task<JoinGameSessionResponse> JoinAsync(JoinGameSessionRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        return runner.RunAsync(state =>
        {
            var party = NplnPartyRules.ForJoin(state.Tokens, call, request.UserDefinitions, request.UserDelegationTokens, state.Now);
            var joined = state.Rooms.Join(request.Name, request.Password, party);
            var response = new JoinGameSessionResponse { GameSession = NplnRoomViews.Describe(joined.Room, call.UserName) };
            foreach (var member in joined.Joined)
            {
                var token = request.IncludeIdTokenUsers.Count == 0 || NplnPartyRules.WantsToken(request.IncludeIdTokenUsers, member.UserName, call.UserName!)
                    ? state.SessionToken(joined.Room, member)
                    : null;
                response.MatchedUserSessions.Add(NplnRoomViews.Matched(joined.Room, member, token));
            }

            return response;
        });
    }

    public Task<SyncGameSessionResponse> SyncAsync(SyncGameSessionRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        return runner.RunAsync(state =>
        {
            var response = new SyncGameSessionResponse();
            response.UserSessions.AddRange(state.Rooms.Sync(request.GameSession?.Name, call.UserName!, request.GameSession, request.KeepAliveOnly));
            return response;
        });
    }

    public Task<GameSessionShortAlias> CreateAliasAsync(CreateGameSessionShortAliasRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        return runner.RunAsync(state => state.Rooms.CreateAlias(request.GameSessionShortAlias?.GameSession, call.UserName!));
    }

    public Task<GameSessionShortAlias> ResolveAliasAsync(GetGameSessionShortAliasRequest request, ServerCallContext context)
    {
        _ = NplnCalls.From(context);
        return runner.RunAsync(state => state.Rooms.ResolveAlias(request.Name));
    }
}
