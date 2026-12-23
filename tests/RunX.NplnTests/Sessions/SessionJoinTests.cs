using Grpc.Core;
using Nn.Npln.Common;
using Nn.Npln.Errdetails;
using Nn.Npln.Gamesync.V1;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Domain;

namespace RunX.NplnTests.Sessions;

/// <summary>Вход в комнату: коды ответов, которых ждёт игра, коды комнат и делегирование.</summary>
public sealed class SessionJoinTests
{
    private const string Current = "tenants/current/users/current";

    [Fact]
    public async Task JoinGameSession_GivesJoinerItsOwnSession_AndFullRoomRefusesWithGameSessionIsFull()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var guests = await host.GuestsAsync(2);
        var name = (await SessionTestRooms.CreateAsync(channel, host.Host, SessionTestRooms.Duo)).GameSession.Name;

        // Ответ входа содержит только сессию вошедшего с токеном, а комната перечисляет обоих.
        var joined = await client.JoinGameSessionAsync(new JoinGameSessionRequest
        {
            Name = name,
            UserDefinitions = { new UserDefinition { User = Current, Team = "bravo" } },
        }, guests[0].Caller);
        var matched = Assert.Single(joined.MatchedUserSessions);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + guests[0].UserName, matched.UserDefinition.User);
        Assert.Equal("bravo", matched.UserDefinition.Team);
        Assert.StartsWith(name + "/userSessions/", matched.UserSession);
        Assert.Equal(3, matched.MatchmakingIdToken.Split('.').Length);
        Assert.Equal(2, joined.GameSession.CurrentParticipantCount);
        Assert.Equal(2, joined.GameSession.UserSessions.Count);

        // Полная комната: игра ищет другую комнату.
        var full = await SessionTestRooms.FailureAsync(async () => await client.JoinGameSessionAsync(
            new JoinGameSessionRequest { Name = name }, guests[1].Caller));
        Assert.Equal(StatusCode.FailedPrecondition, full?.StatusCode);
        Assert.Equal(NError.Types.FailedPreconditionDetailCode.FailedPreconditionGameSessionIsFull, NplnTestServer.ErrorDetail(full!)?.FailedPreconditionDetailCode);

        // Повторный вход того же игрока не занимает второе место.
        await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = name }, guests[0].Caller);
        Assert.Equal(2, (await client.GetGameSessionAsync(new GetGameSessionRequest { Name = name }, host.Host.Caller)).CurrentParticipantCount);
    }

    [Fact]
    public async Task JoinGameSession_WithWrongPassword_IsPermissionDeniedWrongPassword()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var guest = await host.AddPlayerAsync(1);
        var name = (await SessionTestRooms.CreateAsync(channel, host.Host, shape: request => request.GameSessionCreationTicket.GameSession.Password = "2468")).GameSession.Name;

        var wrong = await SessionTestRooms.FailureAsync(async () => await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = name, Password = "0000" }, guest.Caller));
        Assert.Equal(StatusCode.PermissionDenied, wrong?.StatusCode);
        Assert.Equal(NError.Types.PermissionDeniedDetailCode.PermissionDeniedGameSessionWrongPassword, NplnTestServer.ErrorDetail(wrong!)?.PermissionDeniedDetailCode);

        var right = await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = name, Password = "2468" }, guest.Caller);
        Assert.Equal("2468", right.GameSession.Password);
    }

    [Fact]
    public async Task JoinGameSession_WhenRoomIsClosed_RefusesNewcomersAndTakesMembersBack()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var guests = await host.GuestsAsync(2);
        var name = (await SessionTestRooms.CreateAsync(channel, host.Host)).GameSession.Name;
        await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = name }, guests[0].Caller);

        // Хост закрыл комнату для новых участников (CloseSessionAsync).
        await client.SyncGameSessionAsync(new SyncGameSessionRequest
        {
            GameSession = new GameSession { Name = name, CanParticipate = false },
        }, host.Host.Caller);
        var closed = await SessionTestRooms.FailureAsync(async () => await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = name }, guests[1].Caller));
        Assert.Equal(StatusCode.FailedPrecondition, closed?.StatusCode);
        Assert.Equal(NError.Types.FailedPreconditionDetailCode.FailedPreconditionGeneric, NplnTestServer.ErrorDetail(closed!)?.FailedPreconditionDetailCode);

        // Участник возвращается и в закрытую комнату.
        await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = name }, guests[0].Caller);
    }

    [Fact]
    public async Task JoinGameSession_AfterHostLeft_IsAbortedGameSessionExpired()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var guests = await host.GuestsAsync(2);
        var ticket = await SessionTestRooms.CreateAsync(channel, host.Host);
        var name = ticket.GameSession.Name;
        await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = name }, guests[0].Caller);
        var alias = await client.CreateGameSessionShortAliasAsync(
            new CreateGameSessionShortAliasRequest { GameSessionShortAlias = new GameSessionShortAlias { GameSession = name } }, host.Host.Caller);

        // Ушедший хост удаляет комнату: его поток KeepUserSession закрыт.
        var access = await SessionTestRooms.SeatOf(ticket).ConnectAsync(channel);
        using var stream = new Gamesync.GamesyncClient(channel).KeepUserSession(SessionTestSeat.Link(access));
        await stream.RequestStream.CompleteAsync();
        await foreach (var _ in stream.ResponseStream.ReadAllAsync())
        {
        }

        var gone = await SessionTestRooms.FailureAsync(async () => await client.GetGameSessionAsync(new GetGameSessionRequest { Name = name }, guests[0].Caller));
        Assert.Equal(StatusCode.Aborted, gone?.StatusCode);
        Assert.Equal(NError.Types.AbortedDetailCode.AbortedGameSessionExpired, NplnTestServer.ErrorDetail(gone!)?.AbortedDetailCode);

        // Комната удалена: это Aborted, а не NotFound, и её код больше не разбирается.
        var join = await SessionTestRooms.FailureAsync(async () => await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = name }, guests[1].Caller));
        Assert.Equal(StatusCode.Aborted, join?.StatusCode);
        var code = await SessionTestRooms.FailureAsync(async () => await client.GetGameSessionShortAliasAsync(new GetGameSessionShortAliasRequest { Name = alias.Name }, guests[1].Caller));
        Assert.Equal(StatusCode.NotFound, code?.StatusCode);
    }

    [Fact]
    public async Task CreateGameSessionShortAlias_OnlyHost_AndGetResolvesAnyCase()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var guest = await host.AddPlayerAsync(1);
        var name = (await SessionTestRooms.CreateAsync(channel, host.Host)).GameSession.Name;
        var request = new CreateGameSessionShortAliasRequest { GameSessionShortAlias = new GameSessionShortAlias { GameSession = name } };

        var anonymous = await SessionTestRooms.FailureAsync(async () => await client.CreateGameSessionShortAliasAsync(request, NplnTestServer.TenantMetadata()));
        Assert.Equal(StatusCode.Unauthenticated, anonymous?.StatusCode);
        var stranger = await SessionTestRooms.FailureAsync(async () => await client.CreateGameSessionShortAliasAsync(request, guest.Caller));
        Assert.Equal(StatusCode.PermissionDenied, stranger?.StatusCode);
        var missing = await SessionTestRooms.FailureAsync(async () => await client.CreateGameSessionShortAliasAsync(
            new CreateGameSessionShortAliasRequest { GameSessionShortAlias = new GameSessionShortAlias { GameSession = NplnNames.CurrentTenant + "/gameSessions/" + Guid.NewGuid() } }, host.Host.Caller));
        Assert.Equal(StatusCode.NotFound, missing?.StatusCode);

        // Коллекция пишется с большой буквы: SDK сравнивает имя побайтно. В коде нет I, O и Z.
        var alias = await client.CreateGameSessionShortAliasAsync(request, host.Host.Caller);
        var code = NplnNames.LastSegment(alias.Name);
        Assert.Equal(NplnTestServer.TenantResource + "/GameSessionShortAliases/" + code, alias.Name);
        Assert.Matches("^[ABCDEFGHJKLMNPQRSTUVWXY]{6}$", code);
        Assert.Equal(name, alias.GameSession);
        Assert.True(alias.ExpireTime.ToDateTimeOffset() > DateTime.UtcNow.AddMinutes(59));
        Assert.Equal(code, (await client.GetGameSessionAsync(new GetGameSessionRequest { Name = name }, host.Host.Caller)).Properties.Fields["_AliasSuffix"].StringValue);

        // Введённый код разбирается в любом регистре.
        var resolved = await client.GetGameSessionShortAliasAsync(
            new GetGameSessionShortAliasRequest { Name = NplnNames.CurrentTenant + "/GameSessionShortAliases/" + code.ToLowerInvariant() }, guest.Caller);
        Assert.Equal(alias.Name, resolved.Name);
        Assert.Equal(name, resolved.GameSession);
        var unknown = await SessionTestRooms.FailureAsync(async () => await client.GetGameSessionShortAliasAsync(
            new GetGameSessionShortAliasRequest { Name = NplnNames.CurrentTenant + "/GameSessionShortAliases/AAAAAA" }, guest.Caller));
        Assert.Equal(StatusCode.NotFound, unknown?.StatusCode);
    }

    [Fact]
    public async Task JoinGameSession_ForAnotherPlayer_RequiresTheirDelegationToken()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var guest = await host.AddPlayerAsync(1);
        var outsider = await host.AddPlayerAsync(2);
        var hostUser = NplnTestServer.TenantResource + "/users/" + host.Host.UserName;
        var name = (await SessionTestRooms.CreateAsync(channel, host.Host)).GameSession.Name;
        var both = new JoinGameSessionRequest
        {
            Name = name,
            UserDefinitions = { new UserDefinition { User = Current }, new UserDefinition { User = hostUser } },
        };

        // От имени второго игрока без его токена делегирования действовать нельзя.
        var denied = await SessionTestRooms.FailureAsync(async () => await client.JoinGameSessionAsync(both, guest.Caller));
        Assert.Equal(StatusCode.PermissionDenied, denied?.StatusCode);
        Assert.Equal(StatusCode.PermissionDenied, (await SessionTestRooms.FailureAsync(async () => await client.IssueUserDelegationTokenAsync(
            new IssueUserDelegationTokenRequest { DelegatorUser = hostUser, MandataryUser = Current }, guest.Caller)))?.StatusCode);
        Assert.Equal(StatusCode.InvalidArgument, (await SessionTestRooms.FailureAsync(async () => await client.IssueUserDelegationTokenAsync(
            new IssueUserDelegationTokenRequest { DelegatorUser = Current }, guest.Caller)))?.StatusCode);

        // Игрок выдаёт токен сам, и только назначенному представителю.
        var issued = await client.IssueUserDelegationTokenAsync(new IssueUserDelegationTokenRequest
        {
            DelegatorUser = Current,
            MandataryUser = NplnTestServer.TenantResource + "/users/" + guest.UserName,
            Attributes = new MapValue { Fields = { ["role"] = new Value { StringValue = "mate" } } },
            DelegationActions = { DelegationAction.AnyParticipation },
        }, host.Host.Caller);
        var detail = issued.UserDelegationDetail;
        Assert.Equal(hostUser, detail.DelegatorUser);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + guest.UserName, detail.MandataryUser);
        Assert.Equal(TimeSpan.FromMinutes(10), detail.Ttl.ToTimeSpan());
        Assert.Equal(DelegationAction.AnyParticipation, Assert.Single(detail.DelegationActions));
        Assert.Equal("mate", detail.Attributes.Fields["role"].StringValue);
        Assert.Contains("\"iss\":\"npln-delegation\"", SessionTestSeat.Payload(detail.UserDelegationToken));

        var joined = await client.JoinGameSessionAsync(new JoinGameSessionRequest
        {
            Name = name,
            UserDefinitions = { new UserDefinition { User = Current }, new UserDefinition { User = hostUser } },
            UserDelegationTokens = { detail.UserDelegationToken },
            IncludeIdTokenUsers = { hostUser },
        }, guest.Caller);
        Assert.Equal(2, joined.MatchedUserSessions.Count);
        Assert.Equal(string.Empty, Assert.Single(joined.MatchedUserSessions, session => session.UserDefinition.User != hostUser).MatchmakingIdToken);
        Assert.NotEqual(string.Empty, Assert.Single(joined.MatchedUserSessions, session => session.UserDefinition.User == hostUser).MatchmakingIdToken);
        Assert.Equal(2, (await client.GetGameSessionAsync(new GetGameSessionRequest { Name = name }, host.Host.Caller)).CurrentParticipantCount);

        // Токен делегирования не переносится на другого представителя.
        var stolen = await SessionTestRooms.FailureAsync(async () => await client.JoinGameSessionAsync(new JoinGameSessionRequest
        {
            Name = name,
            UserDefinitions = { new UserDefinition { User = Current }, new UserDefinition { User = hostUser } },
            UserDelegationTokens = { detail.UserDelegationToken },
        }, outsider.Caller));
        Assert.Equal(StatusCode.PermissionDenied, stolen?.StatusCode);
    }

    [Fact]
    public async Task IssueMatchmakingIdToken_RequiresDelegationForAnotherPlayer()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var guest = await host.AddPlayerAsync(1);
        var outsider = await host.AddPlayerAsync(2);
        var name = (await SessionTestRooms.CreateAsync(channel, host.Host)).GameSession.Name;
        await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = name }, guest.Caller);
        var hostUser = NplnTestServer.TenantResource + "/users/" + host.Host.UserName;

        var own = await client.IssueMatchmakingIdTokenAsync(new IssueMatchmakingIdTokenRequest { GameSession = name, Users = { Current } }, guest.Caller);
        var matched = Assert.Single(own.MatchedUserSessions);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + guest.UserName, matched.UserDefinition.User);
        Assert.Equal(3, matched.MatchmakingIdToken.Split('.').Length);
        Assert.Equal(name, own.GameSession.Name);

        var denied = await SessionTestRooms.FailureAsync(async () => await client.IssueMatchmakingIdTokenAsync(
            new IssueMatchmakingIdTokenRequest { GameSession = name, Users = { hostUser } }, guest.Caller));
        Assert.Equal(StatusCode.PermissionDenied, denied?.StatusCode);

        // Делегирование с другим действием не даёт права на участие.
        var acceptance = await client.IssueUserDelegationTokenAsync(new IssueUserDelegationTokenRequest
        {
            DelegatorUser = Current,
            MandataryUser = NplnTestServer.TenantResource + "/users/" + guest.UserName,
            DelegationActions = { DelegationAction.Acceptance },
        }, host.Host.Caller);
        Assert.Equal(StatusCode.PermissionDenied, (await SessionTestRooms.FailureAsync(async () => await client.IssueMatchmakingIdTokenAsync(
            new IssueMatchmakingIdTokenRequest { GameSession = name, Users = { hostUser }, UserDelegationTokens = { acceptance.UserDelegationDetail.UserDelegationToken } }, guest.Caller)))?.StatusCode);

        var participation = await client.IssueUserDelegationTokenAsync(new IssueUserDelegationTokenRequest
        {
            MandataryUser = NplnTestServer.TenantResource + "/users/" + guest.UserName,
            DelegationActions = { DelegationAction.AnyParticipation },
        }, host.Host.Caller);
        var granted = await client.IssueMatchmakingIdTokenAsync(new IssueMatchmakingIdTokenRequest
        {
            GameSession = name,
            Users = { Current, hostUser },
            UserDelegationTokens = { participation.UserDelegationDetail.UserDelegationToken },
        }, guest.Caller);
        Assert.Equal(2, granted.MatchedUserSessions.Count);
        Assert.All(granted.MatchedUserSessions, session => Assert.NotEqual(string.Empty, session.MatchmakingIdToken));

        // Список include ограничивает выдачу токенов: чужой токен не уходит.
        var limited = await client.IssueMatchmakingIdTokenAsync(new IssueMatchmakingIdTokenRequest
        {
            GameSession = name,
            Users = { Current, hostUser },
            UserDelegationTokens = { participation.UserDelegationDetail.UserDelegationToken },
            IncludeIdTokenUsers = { Current },
        }, guest.Caller);
        Assert.Equal(string.Empty, Assert.Single(limited.MatchedUserSessions, session => session.UserDefinition.User == hostUser).MatchmakingIdToken);

        var absent = await SessionTestRooms.FailureAsync(async () => await client.IssueMatchmakingIdTokenAsync(
            new IssueMatchmakingIdTokenRequest { GameSession = name, Users = { NplnTestServer.TenantResource + "/users/" + outsider.UserName } }, guest.Caller));
        Assert.Equal(StatusCode.PermissionDenied, absent?.StatusCode);
        var unknown = await SessionTestRooms.FailureAsync(async () => await client.IssueMatchmakingIdTokenAsync(
            new IssueMatchmakingIdTokenRequest { GameSession = NplnNames.CurrentTenant + "/gameSessions/" + Guid.NewGuid(), Users = { Current } }, guest.Caller));
        Assert.Equal(StatusCode.NotFound, unknown?.StatusCode);
    }
}
