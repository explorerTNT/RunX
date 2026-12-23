using Grpc.Core;
using Nn.Npln.Matchmaking.V1;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>Служба nn.npln.matchmaking.v1.Matchmaker: публичный подбор по билетам.</summary>
public sealed class MatchmakerService(NplnMatchmakingCommands matchmaking) : Matchmaker.MatchmakerBase
{
    public override Task<MatchmakingTicket> CreateMatchmakingTicket(CreateMatchmakingTicketRequest request, ServerCallContext context) =>
        matchmaking.CreateAsync(request, context);

    public override Task TrackMatchmakingTicket(TrackMatchmakingTicketRequest request, IServerStreamWriter<MatchmakingTicket> responseStream, ServerCallContext context) =>
        matchmaking.TrackAsync(request, responseStream, context);

    public override Task<Google.Protobuf.WellKnownTypes.Empty> CancelMatchmakingTicket(CancelMatchmakingTicketRequest request, ServerCallContext context) =>
        matchmaking.CancelAsync(request, context);

    public override Task<Acceptance> CreateAcceptance(CreateAcceptanceRequest request, ServerCallContext context) =>
        matchmaking.AcceptAsync(request, context);
}
