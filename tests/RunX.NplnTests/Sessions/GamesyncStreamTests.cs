using Google.Protobuf;
using Grpc.Core;
using Nn.Npln.Common;
using Nn.Npln.Gamesync.V1;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Adapters.Sessions;
using static RunX.NplnTests.Sessions.SessionTestRooms;

namespace RunX.NplnTests.Sessions;

/// <summary>Поток KeepUserSession: присутствие игрока и подписка на документы, почтовый ящик сигналов.</summary>
public sealed class GamesyncStreamTests
{
    private const string Mutable = "docs/__stg/All";

    private const string Stations = "docs/__pgn/All/__pus";

    private const string States = "docs/__pgn/All/__stu";

    private static readonly TimeSpan NoRefresh = TimeSpan.FromHours(1);

    /// <summary>Запускает сервер без периодического обновления: наблюдатели получают только события.</summary>
    private static Task<SessionTestHost> StartAsync() => SessionTestHost.StartAsync(options => options.DocumentRefreshInterval = NoRefresh);

    private static async Task<KeepUserSessionResponse> NextAsync(AsyncDuplexStreamingCall<KeepUserSessionRequest, KeepUserSessionResponse> stream) =>
        Assert.IsType<KeepUserSessionResponse>(await SessionTestSeat.NextAsync(stream.ResponseStream));

    private static Task WriteAsync(AsyncDuplexStreamingCall<KeepUserSessionRequest, KeepUserSessionResponse> stream, KeepUserSessionRequest request) =>
        stream.RequestStream.WriteAsync(request);

    [Fact]
    public async Task KeepUserSession_Echoes_AndListsWatchedDocumentsAsExisting()
    {
        await using var host = await StartAsync();
        using var channel = host.CreateChannel();
        var gamesync = new Gamesync.GamesyncClient(channel);
        var seat = SessionTestRooms.SeatOf(await SessionTestRooms.CreateAsync(channel, host.Host));
        var link = await SessionTestSeat.OpenAsync(channel, seat);

        // Без токена сессии поток не открывается.
        using (var anonymous = gamesync.KeepUserSession(NplnTestServer.TenantMetadata()))
        {
            var refused = await Assert.ThrowsAsync<RpcException>(async () => await anonymous.ResponseStream.ReadAllAsync().FirstOrDefaultAsync());
            Assert.Equal(StatusCode.Unauthenticated, refused.StatusCode);
        }

        using var stream = gamesync.KeepUserSession(link);
        Assert.Equal("BidirectionalStreaming", (await stream.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        await WriteAsync(stream, new KeepUserSessionRequest { Echo = "ping-1" });
        Assert.Equal("ping-1", (await NextAsync(stream)).Echo);

        // Цель из двух документов: подтверждение, текущие документы как EXIST, конец перечисления.
        await WriteAsync(stream, SessionTestSeat.Watch("t1", null, Mutable, "docs/__us/" + seat.UserSessionId));
        var updated = (await NextAsync(stream)).TargetChange;
        Assert.Equal(("t1", TargetChange.Types.TargetChangeType.Updated), (updated.TargetId, updated.TargetChangeType));
        var mutable = (await NextAsync(stream)).DocumentChange;
        Assert.Equal(("t1", DocumentChange.Types.DocumentChangeType.Exist, Mutable), (mutable.TargetId, mutable.DocumentChangeType, mutable.Document.Name));
        Assert.Equal(seat.GameSessionId, mutable.Document.Fields.Fields["gsid"].StringValue);
        var session = (await NextAsync(stream)).DocumentChange;
        Assert.Equal(("t1", DocumentChange.Types.DocumentChangeType.Exist, "docs/__us/" + seat.UserSessionId), (session.TargetId, session.DocumentChangeType, session.Document.Name));
        Assert.Equal(host.Host.UserName, session.Document.Fields.Fields["uid"].StringValue);
        var listed = (await NextAsync(stream)).TargetChange;
        Assert.Equal(("t1", TargetChange.Types.TargetChangeType.Listed), (listed.TargetId, listed.TargetChangeType));

        // Коллекция станций: документ хоста с серверными полями.
        await WriteAsync(stream, SessionTestSeat.Watch("t2", Stations));
        var listing = await SessionTestSeat.UntilListedAsync(stream, "t2");
        var station = Assert.Single(listing, response => response.DocumentChange is not null).DocumentChange.Document;
        Assert.Equal(Stations + "/" + seat.UserSessionId, station.Name);
        Assert.Equal(1, station.Fields.Fields["upcsid"].IntegerValue);
        Assert.Equal(host.Host.UserName, station.Fields.Fields["uid"].StringValue);

        // Цель без имени получает числовой идентификатор, удалённая цель подтверждается.
        await WriteAsync(stream, SessionTestSeat.Watch(string.Empty, null, Mutable));
        Assert.Equal("1", (await SessionTestSeat.UntilListedAsync(stream, "1")).First().TargetChange.TargetId);
        await WriteAsync(stream, new KeepUserSessionRequest { DeleteTarget = new DeleteTargetRequest { Name = "t1" } });
        var deleted = (await NextAsync(stream)).TargetChange;
        Assert.Equal(("t1", TargetChange.Types.TargetChangeType.Deleted), (deleted.TargetId, deleted.TargetChangeType));

        // Закрытый игрой поток завершается без ошибки.
        await stream.RequestStream.CompleteAsync();
        Assert.Null(await SessionTestSeat.NextAsync<KeepUserSessionResponse>(stream.ResponseStream));
    }

    [Fact]
    public async Task KeepUserSession_DeliversMailboxSignalsAndPeerStations()
    {
        await using var host = await StartAsync();
        using var channel = host.CreateChannel();
        var gamesync = new Gamesync.GamesyncClient(channel);
        var guest = await host.AddPlayerAsync(1);
        var (hostSeat, guestSeat, hostLink, guestLink) = await SessionTestRooms.PairAsync(channel, host, guest);
        using var hostStream = gamesync.KeepUserSession(hostLink);
        using var guestStream = gamesync.KeepUserSession(guestLink);
        await WriteAsync(hostStream, SessionTestSeat.Watch("inbox", null, States + "/" + hostSeat.UserSessionId));
        await SessionTestSeat.UntilListedAsync(hostStream, "inbox");
        await WriteAsync(hostStream, SessionTestSeat.Watch("stations", Stations));

        // В коллекции станций оба подключённых игрока.
        Assert.Equal(2, (await SessionTestSeat.UntilListedAsync(hostStream, "stations")).Count(response => response.DocumentChange is not null));

        // Гость кладёт сигнал в почтовый ящик хоста: хост читает его из своего документа.
        var mailbox = States + "/" + hostSeat.UserSessionId;
        var signal = Update(mailbox, ("pl", new Value { BytesValue = ByteString.CopyFromUtf8("hello") }));
        await gamesync.WriteDocumentsAsync(new WriteDocumentsRequest { WriteOperations = { new WriteOperation { UpdateDocument = signal } } }, guestLink);
        var mail = (await NextAsync(hostStream)).DocumentChange;
        Assert.Equal(("inbox", DocumentChange.Types.DocumentChangeType.Updated, mailbox), (mail.TargetId, mail.DocumentChangeType, mail.Document.Name));
        Assert.Equal("hello", mail.Document.Fields.Fields["pl"].BytesValue.ToStringUtf8());

        // Повтор того же сообщения доставляется заново: сигнальное сообщение не должно теряться.
        await gamesync.WriteDocumentsAsync(new WriteDocumentsRequest { WriteOperations = { new WriteOperation { UpdateDocument = signal } } }, guestLink);
        Assert.Equal("hello", (await NextAsync(hostStream)).DocumentChange.Document.Fields.Fields["pl"].BytesValue.ToStringUtf8());

        // Контактный блоб гостя обновляет его документ станции, и хост видит его с серверными полями,
        // а не с временными идентификаторами консоли.
        await gamesync.WriteDocumentsAsync(new WriteDocumentsRequest
        {
            WriteOperations =
            {
                new WriteOperation
                {
                    UpdateDocument = Update(Stations + "/" + guestSeat.UserSessionId, ("d", Text("blob")), ("upcsid", Number(0)), ("uid", Text(string.Empty))),
                },
            },
        }, guestLink);
        var station = (await NextAsync(hostStream)).DocumentChange;
        Assert.Equal(("stations", DocumentChange.Types.DocumentChangeType.Updated), (station.TargetId, station.DocumentChangeType));
        Assert.Equal(2, station.Document.Fields.Fields["upcsid"].IntegerValue);
        Assert.Equal(guest.UserName, station.Document.Fields.Fields["uid"].StringValue);
        Assert.Equal("blob", station.Document.Fields.Fields["d"].StringValue);
    }

    [Fact]
    public async Task ClosedStreamMeansLeaving_OthersLearnAndTheHostTakesTheRoom()
    {
        await using var host = await StartAsync();
        using var channel = host.CreateChannel();
        var gamesync = new Gamesync.GamesyncClient(channel);
        var guest = await host.AddPlayerAsync(1);
        var (hostSeat, guestSeat, hostLink, guestLink) = await SessionTestRooms.PairAsync(channel, host, guest);
        using var hostStream = gamesync.KeepUserSession(hostLink);
        using var guestStream = gamesync.KeepUserSession(guestLink);
        await WriteAsync(hostStream, SessionTestSeat.Watch("stations", Stations));
        await SessionTestSeat.UntilListedAsync(hostStream, "stations");
        await gamesync.WriteDocumentsAsync(new WriteDocumentsRequest
        {
            WriteOperations = { new WriteOperation { UpdateDocument = Update(Stations + "/" + guestSeat.UserSessionId, ("d", Text("blob"))) } },
        }, guestLink);
        Assert.Equal(Stations + "/" + guestSeat.UserSessionId, (await NextAsync(hostStream)).DocumentChange.Document.Name);

        // Гость закрыл поток: его станция исчезает для остальных, комната остаётся у хоста.
        await guestStream.RequestStream.CompleteAsync();
        Assert.Null(await SessionTestSeat.NextAsync<KeepUserSessionResponse>(guestStream.ResponseStream));
        var departed = (await NextAsync(hostStream)).DocumentChange;
        Assert.Equal((DocumentChange.Types.DocumentChangeType.Deleted, Stations + "/" + guestSeat.UserSessionId), (departed.DocumentChangeType, departed.Document.Name));
        var client = new GameSessionService.GameSessionServiceClient(channel);
        Assert.Equal(1, (await client.GetGameSessionAsync(new GetGameSessionRequest { Name = hostSeat.GameSessionName }, host.Host.Caller)).CurrentParticipantCount);
        Assert.Equal(StatusCode.PermissionDenied, (await SessionTestRooms.FailureAsync(async () => await gamesync.WriteDocumentsAsync(
            new WriteDocumentsRequest { WriteOperations = { new WriteOperation { UpdateDocument = Update("docs/late", ("x", Number(1))) } } }, guestLink)))?.StatusCode);

        // Ушедший хост удаляет комнату, и потоки остальных завершаются.
        await hostStream.RequestStream.CompleteAsync();
        Assert.Null(await SessionTestSeat.NextAsync<KeepUserSessionResponse>(hostStream.ResponseStream));
    }

    [Fact]
    public async Task HostLeaving_EndsTheStreamsOfEveryoneElse()
    {
        await using var host = await StartAsync();
        using var channel = host.CreateChannel();
        var gamesync = new Gamesync.GamesyncClient(channel);
        var guest = await host.AddPlayerAsync(1);
        var (_, _, hostLink, guestLink) = await SessionTestRooms.PairAsync(channel, host, guest);
        using var hostStream = gamesync.KeepUserSession(hostLink);
        using var guestStream = gamesync.KeepUserSession(guestLink);
        await WriteAsync(guestStream, SessionTestSeat.Watch("room", null, Mutable));
        await SessionTestSeat.UntilListedAsync(guestStream, "room");

        await hostStream.RequestStream.CompleteAsync();
        Assert.Null(await SessionTestSeat.NextAsync<KeepUserSessionResponse>(hostStream.ResponseStream));

        // Комнаты больше нет: поток гостя заканчивается, а его токен больше не годится.
        Assert.Null(await SessionTestSeat.NextAsync<KeepUserSessionResponse>(guestStream.ResponseStream));
        var gone = await SessionTestRooms.FailureAsync(async () => await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = Mutable }, guestLink));
        Assert.Equal(StatusCode.Aborted, gone?.StatusCode);
    }

    [Fact]
    public async Task ReconnectedPlayer_StaysInTheRoom_WhenTheSupersededStreamCloses()
    {
        await using var host = await StartAsync();
        using var channel = host.CreateChannel();
        var gamesync = new Gamesync.GamesyncClient(channel);
        var seat = SessionTestRooms.SeatOf(await SessionTestRooms.CreateAsync(channel, host.Host));
        using var superseded = gamesync.KeepUserSession(await SessionTestSeat.OpenAsync(channel, seat));
        await WriteAsync(superseded, SessionTestSeat.Watch("room", null, Mutable));
        await SessionTestSeat.UntilListedAsync(superseded, "room");

        // Игрок переподключился новым потоком: закрытие прежнего потока не считается уходом.
        using var current = gamesync.KeepUserSession(await SessionTestSeat.OpenAsync(channel, seat));
        await WriteAsync(current, new KeepUserSessionRequest { Echo = "still-here" });
        Assert.Equal("still-here", (await NextAsync(current)).Echo);
        superseded.Dispose();
        Assert.True(await SessionTestRooms.WaitUntilAsync(async () => host.Service<NplnWatchHub>().Count == 1));

        var room = await new GameSessionService.GameSessionServiceClient(channel).GetGameSessionAsync(
            new GetGameSessionRequest { Name = seat.GameSessionName }, host.Host.Caller);
        Assert.Equal(1, room.CurrentParticipantCount);
        await WriteAsync(current, new KeepUserSessionRequest { Echo = "after" });
        Assert.Equal("after", (await NextAsync(current)).Echo);

        // Закрытие нового потока означает уход: хост уносит комнату.
        await current.RequestStream.CompleteAsync();
        Assert.Null(await SessionTestSeat.NextAsync<KeepUserSessionResponse>(current.ResponseStream));
        RpcException? gone = null;
        Assert.True(await SessionTestRooms.WaitUntilAsync(async () =>
            (gone = await SessionTestRooms.FailureAsync(async () => await new GameSessionService.GameSessionServiceClient(channel)
                .GetGameSessionAsync(new GetGameSessionRequest { Name = seat.GameSessionName }, host.Host.Caller))) is not null));
        Assert.Equal(StatusCode.Aborted, gone!.StatusCode);
    }
}
