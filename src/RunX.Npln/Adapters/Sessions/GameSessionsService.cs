using Grpc.Core;
using Nn.Npln.Matchmaking.V1;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Служба nn.npln.matchmaking.v1.GameSessionService: комнаты с хостом, коды комнат, токены
/// делегирования и подключение к сети (измерение задержки, STUN и TURN). Правила вынесены
/// в команды, здесь только транспорт.
/// </summary>
public sealed class GameSessionsService(
    NplnRoomCommands rooms,
    NplnRoomEntryCommands entry,
    NplnDelegationCommands delegation,
    NplnConnectivityCommands connectivity) : GameSessionService.GameSessionServiceBase
{
    public override Task<GameSessionCreationTicket> CreateGameSessionCreationTicket(CreateGameSessionCreationTicketRequest request, ServerCallContext context) =>
        rooms.CreateAsync(request, context);

    public override Task TrackGameSessionCreationTicket(TrackGameSessionCreationTicketRequest request, IServerStreamWriter<GameSessionCreationTicket> responseStream, ServerCallContext context) =>
        rooms.TrackAsync(request, responseStream, context);

    public override Task<Google.Protobuf.WellKnownTypes.Empty> CancelGameSessionCreationTicket(CancelGameSessionCreationTicketRequest request, ServerCallContext context) =>
        rooms.CancelAsync(request, context);

    public override Task<GameSession> GetGameSession(GetGameSessionRequest request, ServerCallContext context) =>
        rooms.GetAsync(request, context);

    public override Task<BatchGetGameSessionsResponse> BatchGetGameSessions(BatchGetGameSessionsRequest request, ServerCallContext context) =>
        rooms.BatchAsync(request, context);

    public override Task<QueryGameSessionsResponse> QueryGameSessions(QueryGameSessionsRequest request, ServerCallContext context) =>
        entry.QueryAsync(request, context);

    public override Task<JoinGameSessionResponse> JoinGameSession(JoinGameSessionRequest request, ServerCallContext context) =>
        entry.JoinAsync(request, context);

    public override Task<SyncGameSessionResponse> SyncGameSession(SyncGameSessionRequest request, ServerCallContext context) =>
        entry.SyncAsync(request, context);

    public override Task<ListUserSessionsResponse> ListUserSessions(ListUserSessionsRequest request, ServerCallContext context) =>
        rooms.ListUserSessionsAsync(request, context);

    public override Task<UserSession> GetUserSession(GetUserSessionRequest request, ServerCallContext context) =>
        rooms.GetUserSessionAsync(request, context);

    public override Task<IssueMatchmakingIdTokenResponse> IssueMatchmakingIdToken(IssueMatchmakingIdTokenRequest request, ServerCallContext context) =>
        delegation.IssueSessionTokensAsync(request, context);

    public override Task<IssueUserDelegationTokenResponse> IssueUserDelegationToken(IssueUserDelegationTokenRequest request, ServerCallContext context) =>
        Task.FromResult(delegation.IssueDelegation(request, context));

    public override Task<IssuePublicKeyResponse> IssuePublicKey(IssuePublicKeyRequest request, ServerCallContext context) =>
        connectivity.IssuePublicKeyAsync(request, context);

    public override Task<GameSessionShortAlias> CreateGameSessionShortAlias(CreateGameSessionShortAliasRequest request, ServerCallContext context) =>
        entry.CreateAliasAsync(request, context);

    public override Task<GameSessionShortAlias> GetGameSessionShortAlias(GetGameSessionShortAliasRequest request, ServerCallContext context) =>
        entry.ResolveAliasAsync(request, context);

    public override Task<IceServerSet> AllocateIceServerSet(AllocateIceServerSetRequest request, ServerCallContext context) =>
        connectivity.AllocateIceAsync(request, context);

    public override Task<ListLatencyMeasurementServersResponse> ListLatencyMeasurementServers(ListLatencyMeasurementServersRequest request, ServerCallContext context) =>
        connectivity.ListLatencyAsync(request, context);
}
