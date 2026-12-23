using Grpc.Core;
using Grpc.Net.Client;
using Nn.Npln.Common;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Ports.Sessions;
using Value = Nn.Npln.Common.Value;

namespace RunX.NplnTests.Sessions;

/// <summary>Действия теста над публичным подбором в том порядке, в каком их делает игра.</summary>
public static class SessionTestMatching
{
    public const string Current = "tenants/current/users/current";

    public const string Minigame = "minigame_config";

    public const string Regular = "regular_match_config";

    /// <summary>Карта целочисленных атрибутов.</summary>
    public static MapValue Attributes(params (string Key, long Value)[] integers)
    {
        var attributes = new MapValue();
        foreach (var (key, value) in integers)
        {
            attributes.Fields[key] = new Value { IntegerValue = value };
        }

        return attributes;
    }

    /// <summary>Билет одного игрока с целочисленными атрибутами очереди.</summary>
    public static CreateMatchmakingTicketRequest Ticket(string config, params (string Key, long Value)[] integers) => new()
    {
        MatchmakingTicket = new MatchmakingTicket
        {
            MatchmakingConfig = "tenants/current/matchmakingConfigs/" + config,
            UserDefinitions = { new UserDefinition { User = Current, Attributes = Attributes(integers) } },
        },
    };

    public static async Task<MatchmakingTicket> CreateAsync(GrpcChannel channel, SessionTestPlayer player, CreateMatchmakingTicketRequest request) =>
        await new Matchmaker.MatchmakerClient(channel).CreateMatchmakingTicketAsync(request, player.Caller);

    /// <summary>Открывает отслеживание билета с токеном для вызывающего.</summary>
    public static AsyncServerStreamingCall<MatchmakingTicket> Track(
        GrpcChannel channel,
        SessionTestPlayer player,
        MatchmakingTicket ticket,
        string[]? include = null,
        string[]? delegation = null) =>
        new Matchmaker.MatchmakerClient(channel).TrackMatchmakingTicket(new TrackMatchmakingTicketRequest
        {
            Name = ticket.Name,
            IncludeIdTokenUsers = { include ?? [Current] },
            UserDelegationTokens = { delegation ?? [] },
        }, player.Caller);

    /// <summary>Открывает отслеживание и возвращает ошибку потока или null, если поток завершился без ошибки.</summary>
    public static async Task<RpcException?> TrackFailsAsync(GrpcChannel channel, Metadata metadata, string ticketName)
    {
        using var call = new Matchmaker.MatchmakerClient(channel).TrackMatchmakingTicket(new TrackMatchmakingTicketRequest { Name = ticketName }, metadata);
        try
        {
            await foreach (var _ in call.ResponseStream.ReadAllAsync().ConfigureAwait(false))
            {
            }

            return null;
        }
        catch (RpcException exception)
        {
            return exception;
        }
    }

    /// <summary>Создаёт билет и сразу открывает его отслеживание. Возвращает поток и первое сообщение.</summary>
    public static async Task<(AsyncServerStreamingCall<MatchmakingTicket> Stream, MatchmakingTicket Searching)> QueueAsync(
        GrpcChannel channel,
        SessionTestPlayer player,
        CreateMatchmakingTicketRequest request,
        string[]? include = null,
        string[]? delegation = null)
    {
        var stream = Track(channel, player, await CreateAsync(channel, player, request), include, delegation);
        var searching = await SessionTestSeat.NextAsync(stream.ResponseStream);
        Assert.Equal(MatchmakingTicket.Types.State.Searching, searching?.State);
        Assert.Null(searching?.GameSession);
        return (stream, searching!);
    }

    /// <summary>Следующее состояние билета в потоке.</summary>
    public static async Task<MatchmakingTicket> NextAsync(AsyncServerStreamingCall<MatchmakingTicket> stream, int limitMilliseconds = 5000) =>
        Assert.IsType<MatchmakingTicket>(await SessionTestSeat.NextAsync(stream.ResponseStream, limitMilliseconds));

    /// <summary>
    /// Билет ещё ищет: отдельный поток того же билета получает только SEARCHING. Поток-проверка
    /// нужен потому, что начатое чтение нельзя прервать, и оно отняло бы сообщение у основного потока.
    /// </summary>
    public static async Task AssertStillSearchingAsync(GrpcChannel channel, SessionTestPlayer player, MatchmakingTicket ticket)
    {
        var probe = Track(channel, player, ticket);
        try
        {
            Assert.Equal(MatchmakingTicket.Types.State.Searching, (await NextAsync(probe)).State);
            Assert.Null(await SessionTestSeat.NextAsync<MatchmakingTicket>(probe.ResponseStream, 700));
        }
        finally
        {
            probe.Dispose();
        }
    }

    /// <summary>Читает PLACING и следующий за ним SUCCEEDED: итог билета в собравшемся пуле.</summary>
    public static async Task<MatchmakingTicket> DoneAsync(AsyncServerStreamingCall<MatchmakingTicket> stream)
    {
        var placing = await NextAsync(stream);
        Assert.Equal(MatchmakingTicket.Types.State.Placing, placing.State);
        Assert.Null(placing.GameSession);
        var done = await NextAsync(stream);
        Assert.Equal(MatchmakingTicket.Types.State.Succeeded, done.State);
        return done;
    }

    /// <summary>Ждёт, пока в состоянии не останется ни одного пула подбора.</summary>
    public static async Task WaitNoPoolsAsync(SessionTestHost host) =>
        Assert.True(await SessionTestRooms.WaitUntilAsync(() => Task.FromResult(
            host.Service<INplnSessionStore>().Transact(state => state.Rooms.Pools.Count()).Value == 0)));
}
