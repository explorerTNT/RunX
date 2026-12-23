using Grpc.Core;
using Google.Protobuf.WellKnownTypes;
using Nn.Npln.Common;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Domain;
using Value = Nn.Npln.Common.Value;

namespace RunX.NplnTests.Sessions;

/// <summary>Поиск комнат, синхронизация и адрес в комнате.</summary>
public sealed class SessionEntryTests
{
    [Fact]
    public async Task QueryGameSessions_ListsPublicJoinableRooms_AndMatchesProperties()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var guest = await host.AddPlayerAsync(1);
        Value Number(long value) => new() { IntegerValue = value };

        // Комната без конфигурации публична по умолчанию, частная битва в поиск не попадает.
        var first = await SessionTestRooms.CreateAsync(channel, host.Host, string.Empty, request =>
            request.GameSessionCreationTicket.GameSession.Properties = new MapValue { Fields = { ["region"] = Number(1), ["mode"] = new Value { StringValue = "X" } } });
        var second = await SessionTestRooms.CreateAsync(channel, guest, string.Empty, request =>
            request.GameSessionCreationTicket.GameSession.Properties = new MapValue { Fields = { ["region"] = Number(2), ["mode"] = new Value { StringValue = "X" } } });
        await SessionTestRooms.CreateAsync(channel, host.Host);

        async Task<QueryGameSessionsResponse> QueryAsync(MapValue? properties, string[]? users = null, int vacancy = 0, int pageSize = 0, Metadata? metadata = null)
        {
            var request = new QueryGameSessionsRequest { Properties = properties, MinVacancyCount = vacancy, PageSize = pageSize, Users = { users ?? [] } };
            return await client.QueryGameSessionsAsync(request, metadata ?? NplnTestServer.TenantMetadata());
        }

        var all = await QueryAsync(null);
        Assert.Equal(new[] { first.GameSession.Name, second.GameSession.Name }, all.GameSessions.Select(session => session.Name).ToArray());
        Assert.Equal(string.Empty, all.NextPageToken);

        Assert.Equal(first.GameSession.Name, Assert.Single((await QueryAsync(new MapValue { Fields = { ["region"] = Number(1) } })).GameSessions).Name);
        Assert.Equal(2, (await QueryAsync(new MapValue { Fields = { ["mode"] = new Value { NullValue = NullValue.NullValue } } })).GameSessions.Count);
        Assert.Empty((await QueryAsync(new MapValue { Fields = { ["region"] = Number(9) } })).GameSessions);

        // Массив в фильтре против скаляра в комнате означает «один из перечисленных».
        Assert.Equal(2, (await QueryAsync(new MapValue { Fields = { ["region"] = new Value { ArrayValue = new ArrayValue { Values = { Number(1), Number(2) } } } } })).GameSessions.Count);
        Assert.Single((await QueryAsync(new MapValue { Fields = { ["region"] = new Value { ArrayValue = new ArrayValue { Values = { Number(1) } } } } })).GameSessions);
        Assert.Empty((await QueryAsync(null, vacancy: 100)).GameSessions);
        Assert.Single((await QueryAsync(null, pageSize: 1)).GameSessions);

        // Поиск по игрокам требует входа и находит только свои комнаты и комнаты друзей.
        var anonymous = await SessionTestRooms.FailureAsync(() => QueryAsync(null, [NplnNames.CurrentTenant + "/users/current"]));
        Assert.Equal(StatusCode.Unauthenticated, anonymous?.StatusCode);
        var own = await QueryAsync(null, [NplnNames.CurrentTenant + "/users/current"], metadata: host.Host.Caller);
        Assert.Equal(2, own.GameSessions.Count);
        Assert.Contains(own.GameSessions, session => session.Name == first.GameSession.Name);
        var strangers = await QueryAsync(null, [NplnTestServer.TenantResource + "/users/" + host.Host.UserName], metadata: guest.Caller);
        Assert.Empty(strangers.GameSessions);
    }

    [Fact]
    public async Task SyncGameSession_OnlyHostChangesTheRoom_AndPublishesItsAddress()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var guest = await host.AddPlayerAsync(1);
        var outsider = await host.AddPlayerAsync(2);
        var name = (await SessionTestRooms.CreateAsync(channel, host.Host)).GameSession.Name;

        // Хост публикует свой адрес и новую форму комнаты через SyncGameSession.
        await client.SyncGameSessionAsync(new SyncGameSessionRequest
        {
            GameSession = new GameSession
            {
                Name = name,
                // Консоль присылает всю комнату, как она её знает: адрес, форму и признаки доступа.
                Host = "192.0.2.10",
                Port = 7777,
                MaxParticipantCount = 2,
                CanParticipate = true,
                Password = "pw",
                Properties = new MapValue { Fields = { ["note"] = new Value { StringValue = "v2" } } },
            },
        }, host.Host.Caller);

        // Присоединившиеся читают адрес и форму из сессии.
        var joined = await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = name, Password = "pw" }, guest.Caller);
        Assert.Equal("192.0.2.10", joined.GameSession.Host);
        Assert.Equal(7777, joined.GameSession.Port);
        Assert.Equal(2, joined.GameSession.MaxParticipantCount);
        Assert.Equal("v2", joined.GameSession.Properties.Fields["note"].StringValue);
        Assert.Equal("private_match_config", joined.GameSession.Properties.Fields["_BaseConfigName"].StringValue);
        Assert.Equal("pw", joined.GameSession.Password);

        // Синхронизация присоединившегося лишь обновляет его активность: форма комнаты не меняется.
        var sync = await client.SyncGameSessionAsync(new SyncGameSessionRequest
        {
            GameSession = new GameSession
            {
                Name = name,
                Host = "203.0.113.99",
                Port = 1,
                MaxParticipantCount = 9,
                CanParticipate = false,
                Properties = new MapValue { Fields = { ["note"] = new Value { StringValue = "spoof" } } },
            },
        }, guest.Caller);
        Assert.Equal(2, sync.UserSessions.Count);
        var room = await client.GetGameSessionAsync(new GetGameSessionRequest { Name = name }, guest.Caller);
        Assert.Equal("192.0.2.10", room.Host);
        Assert.Equal(7777, room.Port);
        Assert.Equal(2, room.MaxParticipantCount);
        Assert.True(room.CanParticipate);
        Assert.Equal("v2", room.Properties.Fields["note"].StringValue);

        // Постороннему синхронизация недоступна, и keep-alive хоста форму комнаты не меняет.
        var denied = await SessionTestRooms.FailureAsync(async () => await client.SyncGameSessionAsync(
            new SyncGameSessionRequest { GameSession = new GameSession { Name = name } }, outsider.Caller));
        Assert.Equal(StatusCode.PermissionDenied, denied?.StatusCode);
        await client.SyncGameSessionAsync(new SyncGameSessionRequest
        {
            GameSession = new GameSession { Name = name, Host = "nope.example", Port = 1 },
            KeepAliveOnly = true,
        }, host.Host.Caller);
        Assert.Equal("192.0.2.10", (await client.GetGameSessionAsync(new GetGameSessionRequest { Name = name }, host.Host.Caller)).Host);
    }

    [Fact]
    public async Task Room_AddressIsNeverInvented_WhenServerHasNoPublicHost()
    {
        // Без публичного имени сервер не придумывает адрес: комната создаётся с пустым адресом.
        await using var host = await SessionTestHost.StartAsync(npln: npln =>
        {
            npln.PublicHost = string.Empty;
            npln.PublicSessionPort = 0;
        });
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var guest = await host.AddPlayerAsync(1);
        var name = (await SessionTestRooms.CreateAsync(channel, host.Host)).GameSession.Name;
        var created = await client.GetGameSessionAsync(new GetGameSessionRequest { Name = name }, host.Host.Caller);
        Assert.Equal(string.Empty, created.Host);
        Assert.Equal(0, created.Port);

        // Адрес появляется только когда его публикует хост, и присоединившийся читает его из сессии.
        await client.SyncGameSessionAsync(new SyncGameSessionRequest
        {
            GameSession = new GameSession { Name = name, Host = "host.example", Port = 9999, CanParticipate = true },
        }, host.Host.Caller);
        var joined = await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = name }, guest.Caller);
        Assert.Equal("host.example", joined.GameSession.Host);
        Assert.Equal(9999, joined.GameSession.Port);
    }
}
