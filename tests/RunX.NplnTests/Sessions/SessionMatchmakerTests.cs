using Grpc.Core;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Domain;
using static RunX.NplnTests.Sessions.SessionTestMatching;

namespace RunX.NplnTests.Sessions;

/// <summary>Публичный подбор: матч образуется только при полном пуле, пулы делятся по дискриминаторам очереди.</summary>
public sealed class SessionMatchmakerTests
{
    [Fact]
    public async Task TrackMatchmakingTicket_WaitsForFullPool_ThenBothTicketsSucceedTogether()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var guest = await host.AddPlayerAsync(1);
        var outsider = await host.AddPlayerAsync(2);
        var client = new GameSessionService.GameSessionServiceClient(channel);

        var ticket = await CreateAsync(channel, host.Host, Ticket(Minigame));
        Assert.Equal(MatchmakingTicket.Types.State.Searching, ticket.State);
        Assert.StartsWith(NplnTestServer.TenantResource + "/matchmakingTickets/", ticket.Name);
        Assert.Equal(NplnTestServer.TenantResource + "/matchmakingConfigs/" + Minigame, ticket.MatchmakingConfig);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + host.Host.UserName, Assert.Single(ticket.UserDefinitions).User);

        using var first = Track(channel, host.Host, ticket);
        Assert.Equal("ServerStreaming", (await first.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var searching = await NextAsync(first);
        Assert.Equal(MatchmakingTicket.Types.State.Searching, searching.State);
        Assert.Null(searching.GameSession);

        // Один игрок не образует матч: консоль отказывается начинать битву при неполном составе.
        await AssertStillSearchingAsync(channel, host.Host, ticket);

        var (guestStream, _) = await QueueAsync(channel, guest, Ticket(Minigame));
        var done = await DoneAsync(guestStream);
        var mine = await DoneAsync(first);
        Assert.Null(await SessionTestSeat.NextAsync<MatchmakingTicket>(first.ResponseStream));
        Assert.Equal(done.GameSession.Name, mine.GameSession.Name);
        Assert.Equal(2, mine.GameSession.MaxParticipantCount);
        Assert.Equal(2, mine.GameSession.CurrentParticipantCount);
        Assert.Equal(SessionTestHost.RunxHost, mine.GameSession.Host);
        Assert.Equal(SessionTestHost.RunxSessionPort, mine.GameSession.Port);
        Assert.Equal(Minigame, mine.GameSession.Properties.Fields["_BaseConfigName"].StringValue);
        Assert.Equal(2, mine.MatchedUserSessions.Count);
        Assert.Equal(2, done.MatchedUserSessions.Count);

        // Токен получает только тот, кто его просил: чужой токен не уходит.
        var mineToken = Assert.Single(mine.MatchedUserSessions, session => session.MatchmakingIdToken.Length > 0);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + host.Host.UserName, mineToken.UserDefinition.User);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + guest.UserName, Assert.Single(done.MatchedUserSessions, session => session.MatchmakingIdToken.Length > 0).UserDefinition.User);

        // Комната подбора не комната: в открытом поиске её нет и по имени в неё не входят.
        Assert.Empty((await client.QueryGameSessionsAsync(new QueryGameSessionsRequest(), outsider.Caller)).GameSessions);
        var byName = await SessionTestRooms.FailureAsync(async () => await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = mine.GameSession.Name }, outsider.Caller));
        Assert.Equal(StatusCode.NotFound, byName?.StatusCode);

        // Исполненный билет при повторном отслеживании повторяет тот же итог.
        using var again = Track(channel, host.Host, ticket);
        Assert.Equal(MatchmakingTicket.Types.State.Searching, (await NextAsync(again)).State);
        Assert.Equal(mine.GameSession.Name, (await DoneAsync(again)).GameSession.Name);
    }

    [Fact]
    public async Task Matchmaker_FormsTheMatchOnlyAtTheConfiguredCapacity()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var players = new[] { host.Host }.Concat(await host.GuestsAsync(8)).ToArray();
        var ninth = await host.AddPlayerAsync(9);

        // Regular Battle собирает восьмерых: семеро ждут.
        var waiting = new List<AsyncServerStreamingCall<MatchmakingTicket>>();
        MatchmakingTicket seventh = null!;
        for (var index = 0; index < 7; index++)
        {
            var (stream, searching) = await QueueAsync(channel, players[index], Ticket(Regular));
            waiting.Add(stream);
            seventh = searching;
        }

        await AssertStillSearchingAsync(channel, players[6], seventh);

        // Восьмой закрывает пул, и все семь получают одну сессию.
        var (eighth, _) = await QueueAsync(channel, players[7], Ticket(Regular));
        var closed = await DoneAsync(eighth);
        Assert.Equal(8, closed.GameSession.MaxParticipantCount);
        Assert.Equal(8, closed.GameSession.CurrentParticipantCount);
        foreach (var stream in waiting)
        {
            Assert.Equal(closed.GameSession.Name, (await DoneAsync(stream)).GameSession.Name);
        }

        // Девятый открывает новый пул и ждёт.
        var (next, ninthSearching) = await QueueAsync(channel, ninth, Ticket(Regular));
        await AssertStillSearchingAsync(channel, ninth, ninthSearching);
        next.Dispose();
    }

    [Fact]
    public async Task Matchmaker_SeparatesPoolsByQueueDiscriminators()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var guests = await host.GuestsAsync(2);

        // Разные match_hash никогда не попадают в один матч.
        var (west, _) = await QueueAsync(channel, host.Host, Ticket(Minigame, ("match_hash", 1111)));
        var (east, eastern) = await QueueAsync(channel, guests[0], Ticket(Minigame, ("match_hash", 2222)));
        await AssertStillSearchingAsync(channel, guests[0], eastern);

        // Совпадающий match_hash закрывает первый пул, второй продолжает ждать.
        var (twin, _) = await QueueAsync(channel, guests[1], Ticket(Minigame, ("match_hash", 1111)));
        Assert.Equal((await DoneAsync(twin)).GameSession.Name, (await DoneAsync(west)).GameSession.Name);
        await AssertStillSearchingAsync(channel, guests[0], eastern);
        east.Dispose();
    }

    [Fact]
    public async Task MatchmakingTicket_ThatOutlivesTheWaitLimit_AnswersTimedOut()
    {
        await using var host = await SessionTestHost.StartAsync(sessions: options => options.MatchmakingWaitLimit = TimeSpan.FromMilliseconds(300));
        using var channel = host.CreateChannel();

        var (stream, _) = await QueueAsync(channel, host.Host, Ticket(Minigame));

        Assert.Equal(MatchmakingTicket.Types.State.TimedOut, (await NextAsync(stream)).State);
        Assert.Null(await SessionTestSeat.NextAsync<MatchmakingTicket>(stream.ResponseStream));
    }

    [Fact]
    public async Task MatchmakingWaitingTicket_ReleasesItsSeat_WhenTheStreamCloses()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var guests = await host.GuestsAsync(2);

        // Игра ушла из поиска, не отменяя билет: её поток закрылся.
        var (abandoned, _) = await QueueAsync(channel, host.Host, Ticket(Minigame));
        abandoned.Dispose();
        await WaitNoPoolsAsync(host);

        // Двое других собираются в матч без ушедшего.
        var (first, _) = await QueueAsync(channel, guests[0], Ticket(Minigame));
        var (second, _) = await QueueAsync(channel, guests[1], Ticket(Minigame));
        var done = await DoneAsync(second);
        Assert.Equal(2, done.GameSession.CurrentParticipantCount);
        Assert.DoesNotContain(done.MatchedUserSessions, session => session.UserDefinition.User.EndsWith("/" + host.Host.UserName, StringComparison.Ordinal));
        Assert.Equal(done.GameSession.Name, (await DoneAsync(first)).GameSession.Name);
    }

    [Fact]
    public async Task CreateAcceptance_EchoesTheCaller()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var client = new Matchmaker.MatchmakerClient(channel);

        var anonymous = await SessionTestRooms.FailureAsync(async () => await client.CreateAcceptanceAsync(
            new CreateAcceptanceRequest { Parent = NplnNames.CurrentTenant, Acceptance = new Acceptance { Accepted = true } }, NplnTestServer.TenantMetadata()));
        Assert.Equal(StatusCode.Unauthenticated, anonymous?.StatusCode);

        var acceptance = await client.CreateAcceptanceAsync(
            new CreateAcceptanceRequest { Parent = NplnNames.CurrentTenant, Acceptance = new Acceptance { Accepted = true, Users = { "tenants/current/users/u-stranger" } } }, host.Host.Caller);
        Assert.StartsWith(NplnTestServer.TenantResource + "/acceptances/", acceptance.Name);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + host.Host.UserName, Assert.Single(acceptance.Users));
        Assert.True(acceptance.Accepted);
    }
}
