using Grpc.Core;
using Nn.Npln.Common;
using Nn.Npln.Gamesync.V1;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Adapters.Sessions;
using RunX.Npln.Ports.Sessions;
using static RunX.NplnTests.Sessions.SessionTestRooms;

namespace RunX.NplnTests.Sessions;

/// <summary>Права на документы службы сессий и судья матча.</summary>
public sealed class GamesyncRefereeTests
{
    private const string Stations = "docs/__pgn/All/__pus";

    private const string Result = "p/docs/@@RefereeResult";

    private const string Request = "p/docs/@@RefereeRequest/";

    private const string Report = "p/docs/@@RefereeReport/";

    private static async Task<KeepUserSessionResponse> NextAsync(AsyncDuplexStreamingCall<KeepUserSessionRequest, KeepUserSessionResponse> stream) =>
        Assert.IsType<KeepUserSessionResponse>(await SessionTestSeat.NextAsync(stream.ResponseStream));

    [Fact]
    public async Task WritesIntoAnotherPlayersStation_OrIntoTheVerdict_AreRefused()
    {
        await using var host = await SessionTestHost.StartAsync(options => options.DocumentRefreshInterval = TimeSpan.FromHours(1));
        using var channel = host.CreateChannel();
        var gamesync = new Gamesync.GamesyncClient(channel);
        var guest = await host.AddPlayerAsync(1);
        var (hostSeat, guestSeat, hostLink, guestLink) = await SessionTestRooms.PairAsync(channel, host, guest);
        var hostStation = Stations + "/" + hostSeat.UserSessionId;
        var guestStation = Stations + "/" + guestSeat.UserSessionId;
        WriteDocumentsRequest Write(params WriteOperation[] operations) => new() { WriteOperations = { operations } };
        var operation = new WriteOperation { UpdateDocument = Update("docs/side", ("x", Number(1))) };

        // Чужая станция: отказ целого набора, без частичной записи.
        var denied = await SessionTestRooms.FailureAsync(async () => await gamesync.WriteDocumentsAsync(
            Write(operation, new WriteOperation { DeleteDocument = new DeleteDocumentRequest { Name = hostStation } }), guestLink));
        Assert.Equal(StatusCode.PermissionDenied, denied?.StatusCode);
        Assert.False((await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = "docs/side" }, hostLink)).Fields.Fields.ContainsKey("x"));

        // Чужой документ сессии, вердикт судьи и чужой отчёт недоступны никому, кроме хозяина и хоста.
        foreach (var name in new[] { "docs/__us/" + hostSeat.UserSessionId, Result + "/1_room", Report + "1_room/User/" + hostSeat.UserSessionId })
        {
            Assert.Equal(StatusCode.PermissionDenied, (await SessionTestRooms.FailureAsync(async () => await gamesync.WriteDocumentsAsync(
                Write(new WriteOperation { UpdateDocument = Update(name, ("v", Text("x"))) }), guestLink)))?.StatusCode);
        }

        await gamesync.WriteDocumentsAsync(Write(new WriteOperation { UpdateDocument = Update(guestStation, ("d", Text("blob"))) }), hostLink);
        Assert.Equal("blob", (await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = guestStation }, hostLink)).Fields.Fields["d"].StringValue);
        await gamesync.WriteDocumentsAsync(Write(new WriteOperation { DeleteDocument = new DeleteDocumentRequest { Name = guestStation } }), hostLink);

        // Свой отчёт игрок пишет сам.
        await gamesync.WriteDocumentsAsync(Write(new WriteOperation { UpdateDocument = Update(Report + "1_room/User/" + guestSeat.UserSessionId, ("team_result", Text("lose"))) }), guestLink);
        Assert.Equal("lose", (await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = Report + "1_room/User/" + guestSeat.UserSessionId }, guestLink)).Fields.Fields["team_result"].StringValue);
    }

    [Fact]
    public async Task Referee_PublishesAcceptedThenKickoffThenDecided_AndHandsTheResultToThePort()
    {
        await using var host = await SessionTestHost.StartAsync(options => options.DocumentRefreshInterval = TimeSpan.FromHours(1));
        using var channel = host.CreateChannel();
        var gamesync = new Gamesync.GamesyncClient(channel);
        var guest = await host.AddPlayerAsync(1);
        var (hostSeat, guestSeat, hostLink, guestLink) = await SessionTestRooms.PairAsync(channel, host, guest);
        using var hostStream = gamesync.KeepUserSession(hostLink);
        await hostStream.RequestStream.WriteAsync(SessionTestSeat.Watch("ref", Result));
        Assert.Equal(TargetChange.Types.TargetChangeType.Listed, (await SessionTestSeat.UntilListedAsync(hostStream, "ref")).Last().TargetChange.TargetChangeType);
        async Task<WriteDocumentsResponse> WriteAsync(Metadata link, string name, params (string Key, Value Value)[] pairs) =>
            await gamesync.WriteDocumentsAsync(new WriteDocumentsRequest { WriteOperations = { new WriteOperation { UpdateDocument = Update(name, pairs) } } }, link);

        // Запрос судьи получает вердикт «принято» с контекстом запроса, составом команд и игроками.
        await WriteAsync(guestLink, Request + "100_room", ("stage", Number(5)), ("game_mode", Text("Regular")), ("battle_id", Text("not echoed")));
        var accepted = (await NextAsync(hostStream)).DocumentChange.Document;
        Assert.Equal(Result + "/100_room", accepted.Name);
        var verdict = accepted.Fields.Fields;
        Assert.Equal(-1, verdict["status"].IntegerValue);
        Assert.Equal("100_room", verdict["request_id"].StringValue);
        Assert.Equal(5, verdict["stage"].IntegerValue);
        Assert.Equal("Regular", verdict["game_mode"].StringValue);
        Assert.Equal(1, verdict["season_id"].IntegerValue);
        Assert.False(verdict.ContainsKey("battle_id"));
        Assert.Equal(hostSeat.GameSessionId.Replace("-", string.Empty, StringComparison.Ordinal), verdict["trace_id"].StringValue);
        Assert.Equal(2, verdict["users"].ArrayValue.Values.Count);
        Assert.Equal(host.Host.UserName, Assert.Single(verdict["teams"].MapValue.Fields["team1"].ArrayValue.Values).StringValue);
        Assert.Equal(guest.UserName, Assert.Single(verdict["teams"].MapValue.Fields["team2"].ArrayValue.Values).StringValue);

        // После @@Profile консоли вердикт переходит в старт.
        await WriteAsync(guestLink, "p/docs/@@Profile/100_room/User/" + guestSeat.UserSessionId);
        Assert.Equal(0, (await NextAsync(hostStream)).DocumentChange.Document.Fields.Fields["status"].IntegerValue);

        // Отчёт даёт итог: контекст сохраняется, результат переносится, итог уходит в порт приёма результатов.
        await WriteAsync(hostLink, Report + "100_room/User/" + hostSeat.UserSessionId, ("team_result", Text("win")), ("personal_result", Text("gold")));
        var decided = (await NextAsync(hostStream)).DocumentChange.Document;
        Assert.Equal(1, decided.Fields.Fields["status"].IntegerValue);
        Assert.Equal("win", decided.Fields.Fields["team_result"].StringValue);
        Assert.Equal("gold", decided.Fields.Fields["personal_result"].StringValue);
        Assert.Equal(5, decided.Fields.Fields["stage"].IntegerValue);
        var sink = host.Service<INplnMatchResultSink>() as InMemoryMatchResultSink;
        Assert.NotNull(sink);
        var result = Assert.Single(sink!.Recent);
        Assert.Equal("100_room", result.RequestId);
        Assert.Equal(hostSeat.GameSessionId, result.GameSessionId);
        Assert.Equal("private_match_config", result.ConfigName);
        Assert.Equal("win", result.Fields["team_result"].StringValue);
        Assert.Equal(2, result.Fields["users"].ArrayValue.Values.Count);

        // Поздний отчёт второго игрока не меняет итог и не выдаёт его дважды.
        await WriteAsync(guestLink, Report + "100_room/User/" + guestSeat.UserSessionId, ("team_result", Text("late")));
        Assert.Null(await SessionTestSeat.NextAsync<KeepUserSessionResponse>(hostStream.ResponseStream, 700));
        Assert.Equal(1, sink.Accepted);
        Assert.Equal("win", (await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = Result + "/100_room" }, guestLink)).Fields.Fields["team_result"].StringValue);
    }
}
