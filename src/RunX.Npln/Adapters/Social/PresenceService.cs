using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Friends.V1;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Служба nn.npln.friends.v1.PresenceService. KeepAlive держит игрока в сети и принимает его присутствие,
/// SubscribePresences отдаёт друзьям изменения присутствия, а не один снимок.
/// </summary>
public sealed class PresenceService(
    SocialOptions options,
    IPresenceRegistry presences,
    INplnPlayerDirectory directory,
    SocialStreamLifetime lifetime,
    TimeProvider clock,
    ILogger<PresenceService> logger) : Nn.Npln.Friends.V1.PresenceService.PresenceServiceBase
{
    /// <summary>
    /// Открывающий сердечный сигнал, затем сигнал по таймеру и ровно один сигнал на каждое обновление присутствия.
    /// Подтверждения (ack) клиента остаются без ответа: игра подтверждает каждый сигнал тут же, и ответ
    /// на подтверждение превращается в петлю (измерено около 2000 сигналов в минуту).
    /// </summary>
    public override Task KeepAlive(IAsyncStreamReader<KeepAliveRequest> requestStream, IServerStreamWriter<KeepAliveResponse> responseStream, ServerCallContext context) =>
        SocialStreams.HoldAsync(
            async token =>
            {
                var call = NplnCalls.From(context);
                IDisposable? lease = null;
                try
                {
                    lease = call.IsAuthenticated ? presences.Enter(call.UserName!) : null;
                    if (lease is null)
                    {
                        logger.LogWarning("NPLN PresenceService KeepAlive: в вызове нет проверенного токена, присутствие игрока не записывается.");
                    }

                    // Открывающий сигнал: из него клиент узнаёт контракт и считает себя подключённым.
                    await responseStream.WriteAsync(NewKeepAlive(), token).ConfigureAwait(false);
                    Task<bool>? reading = null;
                    while (true)
                    {
                        reading ??= requestStream.MoveNext(token);
                        bool arrived;
                        try
                        {
                            arrived = await reading.WaitAsync(options.PresenceBeat, clock, token).ConfigureAwait(false);
                        }
                        catch (TimeoutException)
                        {
                            await responseStream.WriteAsync(NewKeepAlive(), token).ConfigureAwait(false);
                            continue;
                        }

                        reading = null;
                        if (!arrived)
                        {
                            return;
                        }

                        var request = requestStream.Current;
                        if (request.RequestCase != KeepAliveRequest.RequestOneofCase.UpdatePresence)
                        {
                            continue;
                        }

                        var attributes = request.UpdatePresence?.Presence?.Attributes;
                        if (call.IsAuthenticated && attributes is not null)
                        {
                            presences.Publish(call.UserName!, attributes);
                        }

                        logger.LogInformation("NPLN PresenceService KeepAlive: обновление присутствия, атрибутов: {Count}.", attributes?.Count ?? 0);
                        await responseStream.WriteAsync(NewKeepAlive(), token).ConfigureAwait(false);
                    }
                }
                finally
                {
                    lease?.Dispose();
                }
            },
            lifetime,
            context);

    /// <summary>Снимок, затем отметка окончания перечисления, затем изменения и сердечные сигналы до конца потока.</summary>
    public override Task SubscribePresences(SubscribePresencesRequest request, IServerStreamWriter<SubscribePresencesResponse> responseStream, ServerCallContext context) =>
        SocialStreams.HoldAsync(
            async token =>
            {
                var call = NplnCalls.From(context);
                var subscription = new PresenceSubscription(call, request.Presences.ToHashSet(StringComparer.Ordinal), presences, directory);
                // Слушатель раньше снимка: изменение между снимком и циклом не теряется.
                await using var signal = presences.Watch();
                await responseStream.WriteAsync(NewPresenceHeartbeat(), token).ConfigureAwait(false);

                var opening = await subscription.CurrentAsync(token).ConfigureAwait(false);
                logger.LogInformation("NPLN PresenceService SubscribePresences: запрошено присутствий {Asked}, в подписке {Count}.", request.Presences.Count, opening.Count);
                // Пустое сообщение presences не отправляется: свежий аккаунт идёт от сердечного сигнала сразу к окончанию.
                if (opening.Count > 0)
                {
                    await responseStream.WriteAsync(subscription.Opening(opening), token).ConfigureAwait(false);
                }

                // Без отметки окончания клиент бесконечно ждёт продолжения списка.
                await responseStream.WriteAsync(new SubscribePresencesResponse { EnumerationDone = new() }, token).ConfigureAwait(false);

                var now = clock.GetUtcNow();
                var nextBeat = now + options.PresenceHeartbeatInterval;
                var nextPoll = now + options.PresencePollInterval;
                while (true)
                {
                    var nearest = nextBeat < nextPoll ? nextBeat : nextPoll;
                    var wait = nearest - clock.GetUtcNow();
                    await signal.WaitAsync(wait < TimeSpan.Zero ? TimeSpan.Zero : wait, clock, token).ConfigureAwait(false);

                    var changes = await subscription.ChangesAsync(token).ConfigureAwait(false);
                    if (changes is not null)
                    {
                        logger.LogInformation("NPLN PresenceService: изменений присутствия {Changed}.", changes.Presences.Presences_.Count);
                        await responseStream.WriteAsync(changes, token).ConfigureAwait(false);
                    }

                    now = clock.GetUtcNow();
                    if (now >= nextPoll)
                    {
                        nextPoll = now + options.PresencePollInterval;
                    }

                    if (now >= nextBeat)
                    {
                        await responseStream.WriteAsync(NewPresenceHeartbeat(), token).ConfigureAwait(false);
                        nextBeat = now + options.PresenceHeartbeatInterval;
                    }
                }
            },
            lifetime,
            context);

    /// <summary>Контракт, по которому клиент пингует: интервал 30 с и срок 50 с, как у настоящей службы.</summary>
    private Heartbeat Contract() => new()
    {
        Interval = Duration.FromTimeSpan(options.PresenceHeartbeatInterval),
        Deadline = Duration.FromTimeSpan(options.PresenceDeadline),
    };

    private KeepAliveResponse NewKeepAlive() => new() { Heartbeat = Contract() };

    private SubscribePresencesResponse NewPresenceHeartbeat() => new() { Heartbeat = Contract() };
}
