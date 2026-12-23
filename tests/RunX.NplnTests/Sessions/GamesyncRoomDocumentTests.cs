using Google.Protobuf;
using Grpc.Core;
using Nn.Npln.Common;
using Nn.Npln.Gamesync.V1;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Domain;
using Value = Nn.Npln.Common.Value;

namespace RunX.NplnTests.Sessions;

/// <summary>Документы комнаты в службе сессий: синтез, запись операций и отражение настроек хоста в комнату.</summary>
public sealed class GamesyncRoomDocumentTests
{
    private const string Mutable = "docs/__stg/All";

    private static UpdateDocumentRequest Update(string name, MapValue fields) => new() { Document = new Document { Name = name, Fields = fields } };

    private static MapValue Fields(params (string Key, Value Value)[] pairs)
    {
        var fields = new MapValue();
        foreach (var (key, value) in pairs)
        {
            fields.Fields[key] = value;
        }

        return fields;
    }

    private static Value Text(string text) => new() { StringValue = text };

    [Fact]
    public async Task GetDocument_SynthesizesTheDocumentsTheConsoleWaitsFor()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var guest = await host.AddPlayerAsync(1);
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var gamesync = new Gamesync.GamesyncClient(channel);
        var ticket = await SessionTestRooms.CreateAsync(channel, host.Host, shape: request => request.GameSessionCreationTicket.GameSession.Password = "777");
        var name = ticket.GameSession.Name;
        await client.SyncGameSessionAsync(new SyncGameSessionRequest
        {
            GameSession = new GameSession { Name = name, Host = "host.example", Port = 9999, CanParticipate = true, Password = "777" },
        }, host.Host.Caller);
        var hostSeat = SessionTestRooms.SeatOf(ticket);
        var guestSeat = SessionTestRooms.SeatOf(await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = name, Password = "777" }, guest.Caller));
        var hostLink = await SessionTestSeat.OpenAsync(channel, hostSeat);
        var guestLink = await SessionTestSeat.OpenAsync(channel, guestSeat);

        var anonymous = await SessionTestRooms.FailureAsync(async () => await gamesync.GetDocumentAsync(
            new GetDocumentRequest { Name = Mutable }, NplnTestServer.TenantMetadata()));
        Assert.Equal(StatusCode.Unauthenticated, anonymous?.StatusCode);

        // Адрес и порт для подключения к службе сессий игра берёт из документа комнаты.
        var mutable = await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = Mutable }, hostLink);
        Assert.Equal(hostSeat.GameSessionId, mutable.Fields.Fields["gsid"].StringValue);
        Assert.Equal("host.example", mutable.Fields.Fields["addr"].StringValue);
        Assert.Equal(9999, mutable.Fields.Fields["p"].IntegerValue);
        Assert.Equal(10, mutable.Fields.Fields["maxu"].IntegerValue);
        Assert.Equal("private_match_config", mutable.Fields.Fields["mcn"].StringValue);
        var settings = mutable.Fields.Fields["rs"].MapValue.Fields;
        Assert.True(settings["cp"].BooleanValue);
        Assert.False(settings["ip"].BooleanValue);
        Assert.Equal("777", settings["pw"].StringValue);
        Assert.Equal("private_match_config", settings["prp"].MapValue.Fields["_BaseConfigName"].StringValue);

        // Документ сессии пользователя: сервер выдаёт ранг, uid и поля принадлежности с конкретным типом.
        var own = await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = "docs/__us/" + hostSeat.UserSessionId }, hostLink);
        Assert.Equal(host.Host.UserName, own.Fields.Fields["uid"].StringValue);
        Assert.Equal(1, own.Fields.Fields["ussid"].IntegerValue);
        Assert.Equal(1, own.Fields.Fields["ucsid"].IntegerValue);
        Assert.Equal(1, own.Fields.Fields["upcsid"].IntegerValue);
        Assert.Equal("All", own.Fields.Fields["pgn"].StringValue);
        Assert.Equal(2, own.Fields.Fields["st"].IntegerValue);
        Assert.Equal(string.Empty, own.Fields.Fields["tn"].StringValue);
        Assert.Empty(own.Fields.Fields["att"].MapValue.Fields);
        Assert.Empty(own.Fields.Fields["ltc"].MapValue.Fields);
        var guestOwn = await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = "docs/__us/" + guestSeat.UserSessionId }, guestLink);
        Assert.Equal(2, guestOwn.Fields.Fields["upcsid"].IntegerValue);
        Assert.Equal(1, (await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = "docs/__us/" + hostSeat.UserSessionId }, guestLink)).Fields.Fields["upcsid"].IntegerValue);

        var state = await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = "docs/__pgn/All/__stu/" + hostSeat.UserSessionId }, hostLink);
        Assert.Equal(host.Host.UserName, state.Fields.Fields["suid"].StringValue);
        Assert.Equal(hostSeat.UserSessionId, state.Fields.Fields["susid"].StringValue);
        Assert.Equal(1, state.Fields.Fields["sussid"].IntegerValue);
        Assert.True(state.Fields.Fields["pl"].BytesValue.IsEmpty);

        var room = await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = "docs/__gs/m" }, guestLink);
        Assert.Equal(7, room.Fields.Fields["bfmax"].IntegerValue);
        Assert.Equal(1, room.Fields.Fields["bfmin"].IntegerValue);
        Assert.False(room.Fields.Fields["ip"].BooleanValue);
        Assert.Equal("777", room.Fields.Fields["pw"].StringValue);
        Assert.Equal("777", (await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = "docs/__gs/ck" }, guestLink)).Fields.Fields["k"].StringValue);
        var counters = await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = "docs/__gs/r" }, guestLink);
        Assert.Equal(2, counters.Fields.Fields["ipc"].IntegerValue);
        var unknown = await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = "docs/unknown" }, guestLink);
        Assert.Equal(string.Empty, Assert.Single(unknown.Fields.Fields).Value.StringValue);
    }

    [Fact]
    public async Task WriteDocuments_ReturnsResults_AndAppliesEveryOperation()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var gamesync = new Gamesync.GamesyncClient(channel);
        var seat = SessionTestRooms.SeatOf(await SessionTestRooms.CreateAsync(channel, host.Host));
        var link = await SessionTestSeat.OpenAsync(channel, seat);

        var anonymous = await SessionTestRooms.FailureAsync(async () => await gamesync.WriteDocumentsAsync(
            new WriteDocumentsRequest(), NplnTestServer.TenantMetadata()));
        Assert.Equal(StatusCode.Unauthenticated, anonymous?.StatusCode);

        var written = await gamesync.WriteDocumentsAsync(new WriteDocumentsRequest
        {
            WriteOperations =
            {
                new WriteOperation { UpdateDocument = Update("docs/a", Fields(("x", new Value { IntegerValue = 1 }))) },
                new WriteOperation { MergeDocument = new MergeDocumentRequest { Document = new Document { Name = "docs/a", Fields = Fields(("y", new Value { IntegerValue = 2 })) } } },
                new WriteOperation
                {
                    TransformDocument = new TransformDocumentRequest
                    {
                        Name = "docs/a",
                        FieldTransforms =
                        {
                            new FieldTransform { FieldPath = "`t`", SetServerValue = FieldTransform.Types.ServerValueType.RequestTime },
                            new FieldTransform { FieldPath = "x", Increment = new Value { IntegerValue = 5 } },
                        },
                    },
                },
                new WriteOperation { DeleteDocument = new DeleteDocumentRequest { Name = "docs/never" } },
            },
        }, link);

        Assert.NotNull(written.CommitTime);
        Assert.Equal(4, written.WriteResults.Count);
        Assert.NotNull(written.WriteResults[0].UpdateResult);
        Assert.NotNull(written.WriteResults[1].UpdateResult);
        Assert.Equal(6, written.WriteResults[2].TransformResult.Results[1].IntegerValue);
        Assert.NotNull(written.WriteResults[3].DeleteResult);
        var stored = await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = "docs/a" }, link);
        Assert.Equal(6, stored.Fields.Fields["x"].IntegerValue);
        Assert.Equal(2, stored.Fields.Fields["y"].IntegerValue);
        Assert.NotNull(stored.Fields.Fields["t"].TimestampValue);

        await gamesync.WriteDocumentsAsync(new WriteDocumentsRequest
        {
            WriteOperations = { new WriteOperation { DeleteDocument = new DeleteDocumentRequest { Name = "docs/a" } } },
        }, link);
        Assert.False((await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = "docs/a" }, link)).Fields.Fields.ContainsKey("x"));
    }

    [Fact]
    public async Task RoomSettingsWrittenByTheHost_MirrorIntoTheGameSession()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var gamesync = new Gamesync.GamesyncClient(channel);
        var guest = await host.AddPlayerAsync(1);
        var ticket = await SessionTestRooms.CreateAsync(channel, host.Host, shape: request => request.GameSessionCreationTicket.GameSession.Password = "777");
        var name = ticket.GameSession.Name;
        var guestSeat = SessionTestRooms.SeatOf(await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = name, Password = "777" }, guest.Caller));
        var hostLink = await SessionTestSeat.OpenAsync(channel, SessionTestRooms.SeatOf(ticket));
        var guestLink = await SessionTestSeat.OpenAsync(channel, guestSeat);
        var settings = Fields(("ip", new Value { BooleanValue = true }), ("cp", new Value { BooleanValue = false }), ("pw", Text("1111")),
            ("prp", new Value { MapValue = new MapValue { Fields = { ["_Pia_SystemData"] = new Value { BytesValue = ByteString.CopyFromUtf8("guest") } } } }));
        var nameRequest = new GetGameSessionRequest { Name = name };

        // Присоединившийся может записать документ настроек, но форма комнаты от этого не меняется.
        await gamesync.WriteDocumentsAsync(new WriteDocumentsRequest
        {
            WriteOperations = { new WriteOperation { UpdateDocument = Update("docs/__gs/m", settings) } },
        }, guestLink);
        var untouched = await client.GetGameSessionAsync(nameRequest, host.Host.Caller);
        Assert.False(untouched.IsPublic);
        Assert.True(untouched.CanParticipate);
        Assert.Equal("777", untouched.Password);

        // Запись хоста про видимость, доступ, пароль и свойства попадает в комнату.
        await gamesync.WriteDocumentsAsync(new WriteDocumentsRequest
        {
            WriteOperations = { new WriteOperation { UpdateDocument = Update("docs/__gs/m", settings) } },
        }, hostLink);
        var mirrored = await client.GetGameSessionAsync(nameRequest, host.Host.Caller);
        Assert.True(mirrored.IsPublic);
        Assert.False(mirrored.CanParticipate);
        Assert.Equal("1111", mirrored.Password);
        Assert.Equal("guest", mirrored.Properties.Fields["_Pia_SystemData"].BytesValue.ToStringUtf8());

        // То же через изменяемые данные комнаты, с вложенным rs; частичная запись не затирает серверные поля.
        await gamesync.WriteDocumentsAsync(new WriteDocumentsRequest
        {
            WriteOperations =
            {
                new WriteOperation
                {
                    UpdateDocument = Update(Mutable, Fields(("rs", new Value
                    {
                        MapValue = new MapValue { Fields = { ["cp"] = new Value { BooleanValue = true }, ["prp"] = new Value { MapValue = new MapValue { Fields = { ["note"] = Text("nested") } } } } },
                    }))),
                },
            },
        }, hostLink);
        var nested = await client.GetGameSessionAsync(nameRequest, host.Host.Caller);
        Assert.True(nested.CanParticipate);
        Assert.Equal("nested", nested.Properties.Fields["note"].StringValue);
        Assert.Equal("private_match_config", nested.Properties.Fields["_BaseConfigName"].StringValue);
        var document = await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = "docs/__gs/m" }, hostLink);
        Assert.Equal(1, document.Fields.Fields["bfmin"].IntegerValue);
        Assert.Equal("1111", document.Fields.Fields["pw"].StringValue);
        Assert.Equal("private_match_config", document.Fields.Fields["prp"].MapValue.Fields["_BaseConfigName"].StringValue);
    }
}
