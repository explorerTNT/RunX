using Grpc.Core;
using Nn.Npln.Common;
using Nn.Npln.Errdetails;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Domain.Sessions;
using static RunX.NplnTests.Sessions.SessionTestMatching;

namespace RunX.NplnTests.Sessions;

/// <summary>Правила билетов подбора: кому они принадлежат, кто может войти в партию, отмена и вместимости.</summary>
public sealed class SessionMatchmakerRulesTests
{
    private static CreateMatchmakingTicketRequest Party(params string[] users) => new()
    {
        MatchmakingTicket = new MatchmakingTicket
        {
            MatchmakingConfig = "tenants/current/matchmakingConfigs/" + Minigame,
            UserDefinitions = { users.Select(user => new UserDefinition { User = user, Team = "alpha" }) },
        },
    };

    [Fact]
    public async Task PartyTicket_RequiresDelegationTokenForEveryOtherPlayer()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var mate = await host.AddPlayerAsync(1);
        var others = await host.GuestsAsync(3);
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var mateUser = NplnTestServer.TenantResource + "/users/" + mate.UserName;

        // От имени второго игрока без его токена делегирования действовать нельзя.
        var denied = await SessionTestRooms.FailureAsync(async () => await CreateAsync(channel, host.Host, Party(Current, mateUser)));
        Assert.Equal(StatusCode.PermissionDenied, denied?.StatusCode);

        // Билет обязан называть конфигурацию, содержать вызывающего и не повторять игроков.
        var foreign = await SessionTestRooms.FailureAsync(async () => await CreateAsync(channel, host.Host, Party(mateUser)));
        Assert.Equal(StatusCode.PermissionDenied, foreign?.StatusCode);
        var noConfig = await SessionTestRooms.FailureAsync(async () => await CreateAsync(channel, host.Host, new CreateMatchmakingTicketRequest()));
        Assert.Equal(StatusCode.InvalidArgument, noConfig?.StatusCode);
        var twice = await SessionTestRooms.FailureAsync(async () => await CreateAsync(channel, host.Host, Party(Current, Current)));
        Assert.Equal(StatusCode.InvalidArgument, twice?.StatusCode);
        var crowd = await SessionTestRooms.FailureAsync(async () => await CreateAsync(channel, host.Host,
            Party(Current, mateUser, "tenants/current/users/a", "tenants/current/users/b", "tenants/current/users/c")));
        Assert.Equal(StatusCode.InvalidArgument, crowd?.StatusCode);

        // С токеном делегирования партия входит целиком, и пул на двоих закрывается сразу.
        var delegation = await client.IssueUserDelegationTokenAsync(new IssueUserDelegationTokenRequest
        {
            DelegatorUser = Current,
            MandataryUser = NplnTestServer.TenantResource + "/users/" + host.Host.UserName,
            DelegationActions = { DelegationAction.AnyParticipation },
        }, mate.Caller);
        var token = delegation.UserDelegationDetail.UserDelegationToken;
        var party = Party(Current, mateUser);
        party.UserDelegationTokens.Add(token);
        var ticket = await CreateAsync(channel, host.Host, party);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + mate.UserName, ticket.UserDefinitions[1].User);
        using var stream = Track(channel, host.Host, ticket, [Current, mateUser], [token]);
        Assert.Equal(MatchmakingTicket.Types.State.Searching, (await NextAsync(stream)).State);
        var done = await DoneAsync(stream);
        Assert.Equal(2, done.MatchedUserSessions.Count);
        Assert.All(done.MatchedUserSessions, session => Assert.NotEqual(string.Empty, session.MatchmakingIdToken));
        Assert.All(done.MatchedUserSessions, session => Assert.Equal("alpha", session.UserDefinition.Team));

        // Токен партии получают только те, кого назвал include_id_token_users.
        var otherDelegation = await client.IssueUserDelegationTokenAsync(new IssueUserDelegationTokenRequest
        {
            DelegatorUser = Current,
            MandataryUser = NplnTestServer.TenantResource + "/users/" + others[1].UserName,
        }, others[0].Caller);
        var secondParty = Party(Current, NplnTestServer.TenantResource + "/users/" + others[0].UserName);
        secondParty.UserDelegationTokens.Add(otherDelegation.UserDelegationDetail.UserDelegationToken);
        using var limited = Track(channel, others[1], await CreateAsync(channel, others[1], secondParty), [Current], [otherDelegation.UserDelegationDetail.UserDelegationToken]);
        Assert.Equal(MatchmakingTicket.Types.State.Searching, (await NextAsync(limited)).State);
        var result = await DoneAsync(limited);
        Assert.Equal(string.Empty, Assert.Single(result.MatchedUserSessions, session => session.UserDefinition.User != NplnTestServer.TenantResource + "/users/" + others[1].UserName).MatchmakingIdToken);
    }

    [Fact]
    public async Task TrackAndCancelMatchmakingTicket_AreOpenOnlyToTheOwner()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var guest = await host.AddPlayerAsync(1);
        var client = new Matchmaker.MatchmakerClient(channel);
        var ticket = await CreateAsync(channel, host.Host, Ticket(Minigame));
        var unknown = NplnTestServer.TenantResource + "/matchmakingTickets/" + Guid.NewGuid();

        Assert.Equal(StatusCode.Unauthenticated, (await TrackFailsAsync(channel, NplnTestServer.TenantMetadata(), ticket.Name))?.StatusCode);
        var stranger = await TrackFailsAsync(channel, guest.Caller, ticket.Name);
        Assert.Equal(StatusCode.PermissionDenied, stranger?.StatusCode);
        var missing = await TrackFailsAsync(channel, host.Host.Caller, unknown);
        Assert.Equal(StatusCode.NotFound, missing?.StatusCode);
        Assert.Equal(NError.Types.NotFoundDetailCode.NotFoundGeneric, NplnTestServer.ErrorDetail(missing!)?.NotFoundDetailCode);

        var cancel = new CancelMatchmakingTicketRequest { Name = ticket.Name };
        Assert.Equal(StatusCode.PermissionDenied, (await SessionTestRooms.FailureAsync(async () => await client.CancelMatchmakingTicketAsync(cancel, guest.Caller)))?.StatusCode);
        await client.CancelMatchmakingTicketAsync(new CancelMatchmakingTicketRequest { Name = unknown }, guest.Caller);
        Assert.Equal(MatchmakingTicket.Types.State.Searching, (await client.CreateMatchmakingTicketAsync(Ticket(Minigame), guest.Caller)).State);
    }

    [Fact]
    public async Task CancelMatchmakingTicket_EndsTheWaitingStreamAsCancelled_AndFreesTheSeat()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var guests = await host.GuestsAsync(2);
        var client = new Matchmaker.MatchmakerClient(channel);

        var (waiting, searching) = await QueueAsync(channel, host.Host, Ticket(Minigame));
        await client.CancelMatchmakingTicketAsync(new CancelMatchmakingTicketRequest { Name = searching.Name }, host.Host.Caller);
        var cancelled = await NextAsync(waiting);
        Assert.Equal(MatchmakingTicket.Types.State.Cancelled, cancelled.State);
        Assert.Null(cancelled.GameSession);
        Assert.Null(await SessionTestSeat.NextAsync(waiting.ResponseStream));

        // Место освобождено: двое других собираются в матч без отменённого.
        var (first, _) = await QueueAsync(channel, guests[0], Ticket(Minigame));
        var (second, _) = await QueueAsync(channel, guests[1], Ticket(Minigame));
        var done = await DoneAsync(second);
        Assert.Equal(2, done.GameSession.CurrentParticipantCount);
        Assert.Equal(done.GameSession.Name, (await DoneAsync(first)).GameSession.Name);

        // Повторный запрос отменённого билета отвечает CANCELLED.
        using var again = Track(channel, host.Host, searching);
        Assert.Equal(MatchmakingTicket.Types.State.Searching, (await NextAsync(again)).State);
        Assert.Equal(MatchmakingTicket.Types.State.Cancelled, (await NextAsync(again)).State);
    }

    [Fact]
    public void Capacities_AndPoolKeys_FollowSplatoonConfigs()
    {
        // Regular, Anarchy, X, Splatfest и Challenge собирают восьмерых.
        foreach (var config in new[] { "regular_match_config", "bankara_match_challenge_oneshot_config", "bankara_match_open_oneshot_config", "x_match_lower_oneshot_config", "x_match_upper_oneshot_config", "fest_match_tricolor_oneshot_config", "league_match_pair_oneshot_config" })
        {
            Assert.Equal(8, NplnMatchmakingConfigs.CapacityOf("tenants/current/matchmakingConfigs/" + config));
        }

        foreach (var config in new[] { "coop_regular_config", "coop_bigrun_config", "coop_team_contest_config" })
        {
            Assert.Equal(4, NplnMatchmakingConfigs.CapacityOf(config));
        }

        Assert.Equal(10, NplnMatchmakingConfigs.CapacityOf("private_match_config"));
        Assert.Equal(2, NplnMatchmakingConfigs.CapacityOf("join_room_2_no_referee_config"));
        Assert.Equal(4, NplnMatchmakingConfigs.CapacityOf("join_room_4_no_referee_config"));
        Assert.Equal(8, NplnMatchmakingConfigs.CapacityOf("join_room_8_no_referee_config"));
        Assert.Equal(2, NplnMatchmakingConfigs.CapacityOf("minigame_config"));
        Assert.Equal(0, NplnMatchmakingConfigs.CapacityOf("unknown_config"));

        // Очередь делится по конфигурации и по каждому заданному дискриминатору.
        var pacific = NplnMatchmakingConfigs.PoolKey("x_match_lower_oneshot_config", SessionTestMatching.Attributes(("match_hash", 1111), ("x_rank_region", 1)));
        Assert.NotEqual(pacific, NplnMatchmakingConfigs.PoolKey("x_match_lower_oneshot_config", SessionTestMatching.Attributes(("match_hash", 1111), ("x_rank_region", 2))));
        Assert.NotEqual(pacific, NplnMatchmakingConfigs.PoolKey("x_match_lower_oneshot_config", SessionTestMatching.Attributes(("match_hash", 2222), ("x_rank_region", 1))));
        Assert.Equal(pacific, NplnMatchmakingConfigs.PoolKey("x_match_lower_oneshot_config", SessionTestMatching.Attributes(("match_hash", 1111), ("x_rank_region", 1), ("nickname", 7))));
        Assert.NotEqual(NplnMatchmakingConfigs.PoolKey("fest_match_regular_normal_config", SessionTestMatching.Attributes(("fest_region", 85))), NplnMatchmakingConfigs.PoolKey("fest_match_regular_normal_config", SessionTestMatching.Attributes(("fest_region", 74))));
        Assert.True(NplnMatchmakingConfigs.IsInvitationOnly("private_match_config"));
        Assert.True(NplnMatchmakingConfigs.IsInvitationOnly("join_room_4_no_referee_config"));
        Assert.False(NplnMatchmakingConfigs.IsInvitationOnly("regular_match_config"));
    }
}
