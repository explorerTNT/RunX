using Grpc.Core;
using Nn.Npln.Common;
using Nn.Npln.Errdetails;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Domain;
using Value = Nn.Npln.Common.Value;

namespace RunX.NplnTests.Sessions;

/// <summary>Комната с хостом: создание, отслеживание и отмена билета, чтение комнаты и срок жизни.</summary>
public sealed class SessionRoomTests
{
    private static readonly GameSessionCreationTicket.Types.State Pending = GameSessionCreationTicket.Types.State.Pending;

    private static readonly GameSessionCreationTicket.Types.State Succeeded = GameSessionCreationTicket.Types.State.Succeeded;

    [Fact]
    public async Task CreateGameSessionCreationTicket_AndTrack_GivesPendingThenSucceededRoom()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var pending = await client.CreateGameSessionCreationTicketAsync(new CreateGameSessionCreationTicketRequest
        {
            GameSessionCreationTicket = new GameSessionCreationTicket
            {
                // Игра называет тенант псевдонимом; в ответе должно стоять настоящее имя.
                MatchmakingConfig = "tenants/current/matchmakingConfigs/private_match_config",
                UserDefinitions = { new UserDefinition { User = "tenants/current/users/current", Team = "alpha" } },
                GameSession = new GameSession { Properties = new MapValue { Fields = { ["vs"] = new Value { IntegerValue = 1 } } } },
            },
        }, host.Host.Caller);

        // Ответ создания: PENDING с запрошенными свойствами, конфигурация под настоящим тенантом.
        Assert.Equal(Pending, pending.State);
        Assert.StartsWith(NplnTestServer.TenantResource + "/gameSessionCreationTickets/", pending.Name);
        Assert.Equal(NplnTestServer.TenantResource + "/matchmakingConfigs/private_match_config", pending.MatchmakingConfig);
        var definition = Assert.Single(pending.UserDefinitions);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + host.Host.UserName, definition.User);
        Assert.Equal("alpha", definition.Team);
        Assert.Equal(1, pending.GameSession.Properties.Fields["vs"].IntegerValue);

        var messages = new List<GameSessionCreationTicket>();
        using var call = client.TrackGameSessionCreationTicket(new TrackGameSessionCreationTicketRequest { Name = pending.Name }, host.Host.Caller);
        Assert.Equal("ServerStreaming", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        await foreach (var ticket in call.ResponseStream.ReadAllAsync())
        {
            messages.Add(ticket);
        }

        // Машина состояний игры должна увидеть переход, а не готовый результат.
        Assert.Equal(new[] { Pending, Succeeded }, messages.Select(message => message.State).ToArray());
        var done = messages[1];
        Assert.Equal(pending.Name, done.Name);
        var room = done.GameSession;
        Assert.StartsWith(NplnTestServer.TenantResource + "/gameSessions/", room.Name);
        Assert.Equal(10, room.MaxParticipantCount);
        Assert.False(room.IsPublic);
        Assert.True(room.CanParticipate);
        Assert.Equal(GameSession.Types.State.Active, room.State);
        Assert.Equal(1, room.CurrentParticipantCount);

        // Адрес в комнате: служба сессий своего сервера RunX из настроек.
        Assert.Equal(SessionTestHost.RunxHost, room.Host);
        Assert.Equal(SessionTestHost.RunxSessionPort, room.Port);
        Assert.Equal("private_match_config", room.Properties.Fields["_BaseConfigName"].StringValue);
        Assert.Equal(string.Empty, room.Properties.Fields["_AliasSuffix"].StringValue);
        Assert.Equal(1, room.Properties.Fields["vs"].IntegerValue);

        var member = Assert.Single(room.UserSessions);
        Assert.StartsWith(room.Name + "/userSessions/", member.Name);
        Assert.Equal(definition.User, member.User);
        Assert.Equal("alpha", member.Team);
        var matched = Assert.Single(done.MatchedUserSessions);
        Assert.Equal(member.Name, matched.UserSession);
        Assert.Equal(3, matched.MatchmakingIdToken.Split('.').Length);
        Assert.Contains("\"gsid\":\"" + NplnNames.LastSegment(room.Name) + "\"", SessionTestSeat.Payload(matched.MatchmakingIdToken));
        Assert.Contains("\"uid\":\"" + host.Host.UserName + "\"", SessionTestSeat.Payload(matched.MatchmakingIdToken));

        var fetched = await client.GetGameSessionAsync(new GetGameSessionRequest { Name = room.Name }, host.Host.Caller);
        Assert.Equal(room.Name, fetched.Name);
        Assert.Equal(member.Name, Assert.Single(fetched.UserSessions).Name);
    }

    [Fact]
    public async Task CreateGameSessionCreationTicket_HonoursHostCapacityAndPublicFlag()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var guest = await host.AddPlayerAsync(1);

        // Явный лимит и признак хоста важнее конфигурации.
        var shaped = await SessionTestRooms.CreateAsync(channel, host.Host, shape: request =>
        {
            request.GameSessionCreationTicket.GameSession.MaxParticipantCount = 4;
            request.GameSessionCreationTicket.GameSession.IsPublic = true;
        });
        Assert.Equal(4, shaped.GameSession.MaxParticipantCount);
        Assert.True(shaped.GameSession.IsPublic);

        // Без явного лимита вместимость даёт конфигурация.
        var duo = await SessionTestRooms.CreateAsync(channel, guest, SessionTestRooms.Duo);
        Assert.Equal(2, duo.GameSession.MaxParticipantCount);
        Assert.False(duo.GameSession.IsPublic);
    }

    [Fact]
    public async Task TrackGameSessionCreationTicket_IsOpenOnlyToItsOwner()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var guest = await host.AddPlayerAsync(1);
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var created = await client.CreateGameSessionCreationTicketAsync(new CreateGameSessionCreationTicketRequest(), host.Host.Caller);

        var anonymous = await SessionTestRooms.TrackFailsAsync(channel, created.Name, NplnTestServer.TenantMetadata());
        Assert.Equal(StatusCode.Unauthenticated, anonymous.StatusCode);
        Assert.Equal(NError.Types.UnauthenticatedDetailCode.UnauthenticatedTokenInvalid, NplnTestServer.ErrorDetail(anonymous)?.UnauthenticatedDetailCode);

        var stranger = await SessionTestRooms.TrackFailsAsync(channel, created.Name, guest.Caller);
        Assert.Equal(StatusCode.PermissionDenied, stranger.StatusCode);

        // Неизвестный билет не ошибка: игра получает от потока состояние FAILED.
        using var missing = client.TrackGameSessionCreationTicket(
            new TrackGameSessionCreationTicketRequest { Name = NplnTestServer.TenantResource + "/gameSessionCreationTickets/" + Guid.NewGuid() }, host.Host.Caller);
        var failed = await missing.ResponseStream.ReadAllAsync().FirstOrDefaultAsync();
        Assert.Equal(GameSessionCreationTicket.Types.State.Failed, failed?.State);

        var malformed = await SessionTestRooms.TrackFailsAsync(channel, "tenants/current/users/current", host.Host.Caller);
        Assert.Equal(StatusCode.InvalidArgument, malformed.StatusCode);
    }

    [Fact]
    public async Task CancelGameSessionCreationTicket_ObeysOwnerAndTicketState()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var guest = await host.AddPlayerAsync(1);
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var query = new QueryGameSessionsRequest();
        var created = await client.CreateGameSessionCreationTicketAsync(new CreateGameSessionCreationTicketRequest(), host.Host.Caller);

        var stranger = await SessionTestRooms.FailureAsync(async () => await
            client.CancelGameSessionCreationTicketAsync(new CancelGameSessionCreationTicketRequest { Name = created.Name }, guest.Caller));
        Assert.Equal(StatusCode.PermissionDenied, stranger?.StatusCode);

        // Отмена ожидающего билета убирает и его комнату.
        Assert.Single((await client.QueryGameSessionsAsync(query, host.Host.Caller)).GameSessions);
        await client.CancelGameSessionCreationTicketAsync(new CancelGameSessionCreationTicketRequest { Name = created.Name }, host.Host.Caller);
        Assert.Empty((await client.QueryGameSessionsAsync(query, host.Host.Caller)).GameSessions);

        // Отмена неизвестного билета не ошибка; отменённый билет отслеживается как CANCELLED.
        await client.CancelGameSessionCreationTicketAsync(
            new CancelGameSessionCreationTicketRequest { Name = NplnTestServer.TenantResource + "/gameSessionCreationTickets/" + Guid.NewGuid() }, host.Host.Caller);
        using var cancelled = client.TrackGameSessionCreationTicket(new TrackGameSessionCreationTicketRequest { Name = created.Name }, host.Host.Caller);
        Assert.Equal(GameSessionCreationTicket.Types.State.Cancelled, (await cancelled.ResponseStream.ReadAllAsync().FirstOrDefaultAsync())?.State);

        // После SUCCEEDED отмена отказана и живая комната не тронута.
        var done = await SessionTestRooms.CreateAsync(channel, host.Host);
        var refused = await SessionTestRooms.FailureAsync(async () => await
            client.CancelGameSessionCreationTicketAsync(new CancelGameSessionCreationTicketRequest { Name = done.Name }, host.Host.Caller));
        Assert.Equal(StatusCode.FailedPrecondition, refused?.StatusCode);
        Assert.Equal(NError.Types.FailedPreconditionDetailCode.FailedPreconditionGeneric, NplnTestServer.ErrorDetail(refused!)?.FailedPreconditionDetailCode);
        Assert.NotNull(await client.GetGameSessionAsync(new GetGameSessionRequest { Name = done.GameSession.Name }, host.Host.Caller));
    }

    [Fact]
    public async Task GetGameSession_HidesPasswordFromNonMembers()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var guest = await host.AddPlayerAsync(1);
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var ticket = await SessionTestRooms.CreateAsync(channel, host.Host, shape: request => request.GameSessionCreationTicket.GameSession.Password = "1234");
        var name = ticket.GameSession.Name;
        var request = new GetGameSessionRequest { Name = name };

        Assert.Equal("1234", (await client.GetGameSessionAsync(request, host.Host.Caller)).Password);
        Assert.Equal(string.Empty, (await client.GetGameSessionAsync(request, guest.Caller)).Password);
        // Анонимный вызов допускается, но пароль скрыт.
        Assert.Equal(string.Empty, (await client.GetGameSessionAsync(request, NplnTestServer.TenantMetadata())).Password);

        var batch = await client.BatchGetGameSessionsAsync(new BatchGetGameSessionsRequest { Names = { name, NplnTestServer.TenantResource + "/gameSessions/" + Guid.NewGuid() } }, guest.Caller);
        var session = Assert.Single(batch.GameSessions);
        Assert.Equal(name, session.Name);
        Assert.Equal(string.Empty, session.Password);
    }

    [Fact]
    public async Task ListUserSessions_AndGetUserSession_NameTheSessionUnderTheRoom()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var seat = SessionTestRooms.SeatOf(await SessionTestRooms.CreateAsync(channel, host.Host));

        var list = await client.ListUserSessionsAsync(new ListUserSessionsRequest { Parent = seat.GameSessionName }, host.Host.Caller);
        var session = Assert.Single(list.UserSessions);
        Assert.Equal(seat.UserSessionName, session.Name);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + host.Host.UserName, session.User);
        Assert.Equal(UserSession.Types.State.Active, session.State);
        Assert.Equal(seat.UserSessionName, (await client.GetUserSessionAsync(new GetUserSessionRequest { Name = seat.UserSessionName }, host.Host.Caller)).Name);

        var missing = await SessionTestRooms.FailureAsync(async () => await client.GetUserSessionAsync(
            new GetUserSessionRequest { Name = seat.GameSessionName + "/userSessions/" + Guid.NewGuid() }, host.Host.Caller));
        Assert.Equal(StatusCode.NotFound, missing?.StatusCode);
        Assert.Equal(NError.Types.NotFoundDetailCode.NotFoundGeneric, NplnTestServer.ErrorDetail(missing!)?.NotFoundDetailCode);
        var unknownParent = await SessionTestRooms.FailureAsync(async () => await client.ListUserSessionsAsync(
            new ListUserSessionsRequest { Parent = NplnTestServer.TenantResource + "/gameSessions/" + Guid.NewGuid() }, host.Host.Caller));
        Assert.Equal(StatusCode.NotFound, unknownParent?.StatusCode);
        var malformed = await SessionTestRooms.FailureAsync(async () => await client.GetUserSessionAsync(
            new GetUserSessionRequest { Name = "tenants/current/users/current" }, host.Host.Caller));
        Assert.Equal(StatusCode.InvalidArgument, malformed?.StatusCode);
    }

    [Fact]
    public async Task Room_LivesWhileHostSyncs_AndExpiresWhenHostFallsSilent()
    {
        await using var host = await SessionTestHost.StartAsync(sessions: options => options.RoomLifetime = TimeSpan.FromMilliseconds(1500));
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var name = (await SessionTestRooms.CreateAsync(channel, host.Host)).GameSession.Name;
        var request = new GetGameSessionRequest { Name = name };
        var keepAlive = new SyncGameSessionRequest { GameSession = new GameSession { Name = name }, KeepAliveOnly = true };

        // Срок жизни комнаты меньше этого интервала: жива она, пока хост синхронизируется.
        for (var round = 0; round < 10; round++)
        {
            await Task.Delay(250);
            await client.SyncGameSessionAsync(keepAlive, host.Host.Caller);
        }

        Assert.Equal(name, (await client.GetGameSessionAsync(request, host.Host.Caller)).Name);

        // Хост замолчал: комната удаляется, и это отличается от «никогда не существовало».
        RpcException? gone = null;
        Assert.True(await SessionTestRooms.WaitUntilAsync(async () =>
            (gone = await SessionTestRooms.FailureAsync(async () => await client.GetGameSessionAsync(request, host.Host.Caller))) is not null, attempts: 200));
        Assert.Equal(StatusCode.Aborted, gone!.StatusCode);
        Assert.Equal(NError.Types.AbortedDetailCode.AbortedGameSessionExpired, NplnTestServer.ErrorDetail(gone)?.AbortedDetailCode);
    }
}
