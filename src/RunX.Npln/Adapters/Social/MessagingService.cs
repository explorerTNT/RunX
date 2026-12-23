using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Errdetails;
using Nn.Npln.Messaging.V1;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Служба nn.npln.messaging.v1.Messaging: личные сообщения между игроками с необязательным подтверждением.
/// Поток RecvMessage открывается сигналом удержания сразу, затем идёт доставка, затем сигналы удержания.
/// </summary>
public sealed class MessagingService(
    SocialOptions options,
    IDirectMessageStore store,
    INplnPlayerDirectory directory,
    INplnSessionCompanions companions,
    SocialStreamLifetime lifetime,
    TimeProvider clock,
    ILogger<MessagingService> logger) : Nn.Npln.Messaging.V1.Messaging.MessagingBase
{
    /// <summary>Сердечный сигнал сразу, затем сообщения и подтверждения после точек возобновления, затем сигналы удержания.</summary>
    public override Task RecvMessage(RecvMessageRequest request, IServerStreamWriter<RecvMessageResponse> responseStream, ServerCallContext context) =>
        SocialStreams.HoldAsync(
            async token =>
            {
                var call = NplnCalls.RequireUser(context);
                var me = SelfUser(call, request.User);
                var afterMessage = Position(request.MessageResumeToken);
                var afterAck = Position(request.AckResumeToken);
                await using var signal = store.Watch(me);
                await responseStream.WriteAsync(OpeningKeepAlive(), token).ConfigureAwait(false);
                var nextBeat = clock.GetUtcNow() + options.MessageBeat;
                while (true)
                {
                    foreach (var response in store.TakePending(me, afterMessage, afterAck))
                    {
                        await responseStream.WriteAsync(response, token).ConfigureAwait(false);
                        if (response.Ack is not null)
                        {
                            afterAck = Position(response.Ack.AckResumeToken);
                        }
                        else if (response.Message is not null)
                        {
                            afterMessage = Position(response.Message.MessageResumeToken);
                        }
                    }

                    var wait = nextBeat - clock.GetUtcNow();
                    if (!await signal.WaitAsync(wait < TimeSpan.Zero ? TimeSpan.Zero : wait, clock, token).ConfigureAwait(false))
                    {
                        await responseStream.WriteAsync(BeatKeepAlive(), token).ConfigureAwait(false);
                        nextBeat = clock.GetUtcNow() + options.MessageBeat;
                    }
                }
            },
            lifetime,
            context);

    /// <summary>
    /// Ставит тело сообщения в очередь каждому получателю. Адресоваться можно себе, друзьям и тем,
    /// с кем отправитель в одной игровой сессии.
    /// </summary>
    public override async Task<SendMessageResponse> SendMessage(SendMessageRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var me = SelfUser(call, request.User);
        var body = request.MessageBody ?? new MessageBody();
        if (request.ReceiverUsers.Count == 0)
        {
            throw InvalidArgument("no receiver");
        }

        if (request.ReceiverUsers.Count > options.MessageMaxReceivers)
        {
            throw InvalidArgument("at most " + options.MessageMaxReceivers.ToString(CultureInfo.InvariantCulture) + " receivers");
        }

        if (body.CalculateSize() > options.MessageMaxBodyBytes)
        {
            throw InvalidArgument("message body over " + options.MessageMaxBodyBytes.ToString(CultureInfo.InvariantCulture) + " bytes");
        }

        var receivers = request.ReceiverUsers.Select(name => ResolveReceiver(name, me)).ToList();
        foreach (var receiver in receivers)
        {
            if (!await SendableAsync(me, receiver, context.CancellationToken).ConfigureAwait(false))
            {
                throw NplnErrors.PermissionDenied("the receiver is neither a friend nor in a session with the sender");
            }
        }

        var delivered = body.Clone();
        if (delivered.MessageRequestId.Length == 0)
        {
            delivered.MessageRequestId = Guid.NewGuid().ToString();
        }

        var now = Timestamp.FromDateTimeOffset(clock.GetUtcNow());
        foreach (var receiver in receivers)
        {
            store.EnqueueMessage(receiver, me, new RecvMessage { MessageBody = delivered.Clone(), SenderUser = call.UserResourceName, SendTime = now });
        }

        logger.LogInformation(
            "NPLN Messaging SendMessage: получателей {Receivers}, тип {Type}, с подтверждением {NeedAck}.",
            receivers.Count,
            NplnMessageTypeLabel.Of(delivered.MessageType),
            delivered.NeedAck);
        return new SendMessageResponse();
    }

    /// <summary>Подтверждения полученных сообщений: каждое снимает сообщение из очереди игрока и доходит отправителю.</summary>
    public override Task<SendAckResponse> SendAck(SendAckRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var me = SelfUser(call, request.User);
        store.Acknowledge(me, call.UserResourceName, request.Acks);
        logger.LogInformation("NPLN Messaging SendAck: подтверждений {Count}.", request.Acks.Count);
        return Task.FromResult(new SendAckResponse());
    }

    /// <summary>Право отправить получателю: себе, другу или игроку из общей сессии.</summary>
    private async Task<bool> SendableAsync(string me, string receiver, CancellationToken cancellationToken)
    {
        if (receiver == me || companions.ShareSession(me, receiver))
        {
            return true;
        }

        var friends = await directory.ListFriendsAsync(me, cancellationToken).ConfigureAwait(false);
        return friends.Any(friend => friend.UserName == receiver);
    }

    private static string ResolveReceiver(string name, string me)
    {
        var receiver = NplnNames.LastSegment(name);
        return receiver == "current" ? me : receiver;
    }

    /// <summary>Поле user должно называть вызывающего: current или его идентификатор.</summary>
    private static string SelfUser(NplnCall call, string named)
    {
        var id = NplnNames.LastSegment(named);
        if (id.Length > 0 && id != "current" && id != call.UserName)
        {
            throw NplnErrors.PermissionDenied("requested user does not match caller");
        }

        return call.UserName!;
    }

    private static long Position(string token) =>
        long.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var position) ? position : 0;

    private RecvMessageResponse OpeningKeepAlive() => new() { KeepAlive = new KeepAlive { IdleTimeout = Duration.FromTimeSpan(options.MessageIdleTimeout) } };

    /// <summary>Периодический сигнал удержания объявляет нулевой простой, как в наблюдаемом трафике.</summary>
    private static RecvMessageResponse BeatKeepAlive() => new() { KeepAlive = new KeepAlive { IdleTimeout = Duration.FromTimeSpan(TimeSpan.Zero) } };

    private static RpcException InvalidArgument(string message) =>
        NplnErrors.Of(StatusCode.InvalidArgument, new NError { InvalidArgumentDetailCode = NError.Types.InvalidArgumentDetailCode.InvalidArgumentGeneric }, message);
}
