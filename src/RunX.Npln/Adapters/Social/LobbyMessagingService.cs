using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Toyohr.V1;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Служба nn.npln.toyohr.v1.LobbyMessaging: личная лента сообщений игрока. Игра держит поток RecvMessage
/// всю сессию и выходит с экрана загрузки, только когда её собственное сообщение NplnLogin вернётся по нему.
/// </summary>
public sealed class LobbyMessagingService(
    SocialOptions options,
    ILobbyFeed feed,
    LobbyMessageCursor cursors,
    SocialStreamLifetime lifetime,
    TimeProvider clock,
    ILogger<LobbyMessagingService> logger) : Nn.Npln.Toyohr.V1.LobbyMessaging.LobbyMessagingBase
{
    /// <summary>
    /// Поток открывается сигналом удержания с маркером возобновления, дальше сообщения и периодические сигналы.
    /// Сам поток не закрывается. При обрыве слушатель снимается.
    /// </summary>
    public override Task RecvMessage(RecvMessageRequest request, IServerStreamWriter<RecvMessageResponse> responseStream, ServerCallContext context) =>
        SocialStreams.HoldAsync(
            async token =>
            {
                var call = NplnCalls.RequireUser(context);
                var lobby = NplnNames.LastSegment(request.Lobby);
                await using var listener = feed.Open(call.UserName!, lobby);
                logger.LogInformation(
                    "NPLN LobbyMessaging RecvMessage открыт: лобби задано: {Lobby}, маркер возобновления задан: {Resume}.",
                    lobby.Length > 0,
                    request.MessageResumeToken.Length > 0);
                await responseStream.WriteAsync(KeepAlive(), token).ConfigureAwait(false);
                while (true)
                {
                    var message = await listener.NextAsync(options.LobbyHeartbeat, clock, token).ConfigureAwait(false);
                    await responseStream.WriteAsync(message is null ? KeepAlive() : new RecvMessageResponse { Message = message }, token).ConfigureAwait(false);
                }
            },
            lifetime,
            context);

    /// <summary>Доставляет тело сообщения названным игрокам, в том числе самому отправителю: так работает вход в лобби.</summary>
    public override Task<Empty> SendMessage(SendMessageRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var receivers = request.ReceiverUsers.Select(NplnNames.LastSegment).ToHashSet(StringComparer.Ordinal);
        var delivered = feed.Deliver(Received(call, request.MessageBody), (userName, _) => receivers.Contains(userName));
        logger.LogInformation(
            "NPLN LobbyMessaging SendMessage: тип {Type}, получателей {Receivers}, себе {Self}, доставлено {Delivered}.",
            NplnMessageTypeLabel.Of(request.MessageBody?.MessageType),
            receivers.Count,
            receivers.Contains(call.UserName!),
            delivered);
        return Task.FromResult(new Empty());
    }

    /// <summary>Доставляет тело сообщения всем, кто слушает лобби.</summary>
    public override Task<Empty> SendLobbyMessage(SendLobbyMessageRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var lobby = NplnNames.LastSegment(request.Lobby);
        var delivered = feed.Deliver(Received(call, request.MessageBody), (_, listened) => listened == lobby);
        logger.LogInformation("NPLN LobbyMessaging SendLobbyMessage: тип {Type}, доставлено {Delivered}.", NplnMessageTypeLabel.Of(request.MessageBody?.MessageType), delivered);
        return Task.FromResult(new Empty());
    }

    /// <summary>
    /// Сообщение для доставки. Отправитель: имя ресурса игрока с настоящим тенантом, а не псевдоним current,
    /// который пишет клиент. У каждой доставки свой возрастающий маркер.
    /// </summary>
    private ReceivedMessage Received(NplnCall call, MessageBody? body) => new()
    {
        MessageBody = body?.Clone() ?? new MessageBody(),
        SenderUser = call.UserResourceName,
        MessageResumeToken = cursors.Next(),
        SendTime = Timestamp.FromDateTimeOffset(clock.GetUtcNow()),
    };

    private RecvMessageResponse KeepAlive() => new()
    {
        KeepAlive = new KeepAlive
        {
            IdleTimeout = Duration.FromTimeSpan(options.LobbyIdleTimeout),
            MessageResumeToken = cursors.Next(),
        },
    };
}
