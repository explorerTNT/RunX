using Google.Protobuf;
using Grpc.Core;
using Nn.Npln.Common;
using Nn.Npln.Gamesync.V1;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Domain;
using Value = Nn.Npln.Common.Value;

namespace RunX.NplnTests.Sessions;

/// <summary>Документы службы сессий: обмен токена, чтение записанного, ленивые записи, транзакции и раунд.</summary>
public sealed class GamesyncDocumentTests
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
    public async Task IssueToken_ExchangesTheIdToken_AndRefreshKeepsTheSession()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var gamesync = new Gamesync.GamesyncClient(channel);
        var seat = SessionTestRooms.SeatOf(await SessionTestRooms.CreateAsync(channel, host.Host));

        var anonymous = await SessionTestRooms.FailureAsync(async () => await gamesync.IssueTokenAsync(
            new IssueTokenRequest { UserSession = seat.UserSessionName }, NplnTestServer.TenantMetadata()));
        Assert.Equal(StatusCode.Unauthenticated, anonymous?.StatusCode);
        var foreign = await SessionTestRooms.FailureAsync(async () => await gamesync.IssueTokenAsync(
            new IssueTokenRequest { UserSession = seat.UserSessionName, MatchmakingIdToken = "e30.eyJhbGciOiJub25lIn0.AA" }, NplnTestServer.TenantMetadata()));
        Assert.Equal(StatusCode.Unauthenticated, foreign?.StatusCode);

        using var call = gamesync.IssueTokenAsync(
            new IssueTokenRequest { UserSession = seat.UserSessionName, MatchmakingIdToken = seat.IdToken }, NplnTestServer.TenantMetadata());
        Assert.Equal("Unary", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var issued = (await call).Token;
        Assert.Equal(seat.UserSessionName, issued.UserSession);
        Assert.Equal(TimeSpan.FromHours(8), issued.Ttl.ToTimeSpan());
        Assert.Equal(3, issued.AccessToken.Split('.').Length);
        Assert.Contains("\"iss\":\"gss\"", SessionTestSeat.Payload(issued.AccessToken));
        Assert.Contains("\"gsid\":\"" + seat.GameSessionId + "\"", SessionTestSeat.Payload(issued.AccessToken));
        Assert.Contains("\"usid\":\"" + seat.UserSessionId + "\"", SessionTestSeat.Payload(issued.AccessToken));

        var refreshed = await gamesync.RefreshTokenAsync(
            new RefreshTokenRequest { UserSession = seat.UserSessionName, RefreshToken = issued.RefreshToken }, NplnTestServer.TenantMetadata());
        Assert.NotEqual(issued.AccessToken, refreshed.Token.AccessToken);
        Assert.Contains("\"usid\":\"" + seat.UserSessionId + "\"", SessionTestSeat.Payload(refreshed.Token.AccessToken));
        var stale = await SessionTestRooms.FailureAsync(async () => await gamesync.RefreshTokenAsync(
            new RefreshTokenRequest { UserSession = seat.UserSessionName, RefreshToken = issued.AccessToken + "x" }, NplnTestServer.TenantMetadata()));
        Assert.Equal(StatusCode.Unauthenticated, stale?.StatusCode);
    }

    /// <summary>
    /// Настоящая консоль открывает для службы обмена сигналами второе соединение по адресу из документа сессии
    /// и не посылает заголовок тенанта (проверка на консоли 26 декабря 2026: с обязательным заголовком игра
    /// получала «метод не реализован» и код 2321-4992). В остальных службах заголовок остаётся обязательным,
    /// чужое значение отвергается и здесь.
    /// </summary>
    [Fact]
    public async Task IssueToken_NeedsNoTenantHeader_ButRejectsAForeignTenant()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var gamesync = new Gamesync.GamesyncClient(channel);
        var seat = SessionTestRooms.SeatOf(await SessionTestRooms.CreateAsync(channel, host.Host));

        using var bare = gamesync.IssueTokenAsync(new IssueTokenRequest { UserSession = seat.UserSessionName, MatchmakingIdToken = seat.IdToken });
        Assert.Equal(seat.UserSessionName, (await bare).Token.UserSession);

        var foreign = await SessionTestRooms.FailureAsync(async () => await gamesync.IssueTokenAsync(
            new IssueTokenRequest { UserSession = seat.UserSessionName, MatchmakingIdToken = seat.IdToken },
            new Metadata { { "npln-tenant-id", "another-tenant" } }));
        Assert.Equal(StatusCode.Unimplemented, foreign?.StatusCode);

        var sessions = new GameSessionService.GameSessionServiceClient(channel);
        var missingElsewhere = await SessionTestRooms.FailureAsync(async () => await sessions.ListUserSessionsAsync(new ListUserSessionsRequest()));
        Assert.Equal(StatusCode.Unimplemented, missingElsewhere?.StatusCode);
    }

    [Fact]
    public async Task ReadDocuments_ListDocuments_AndQueryCollectionIds_ServeStoredDocuments()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var gamesync = new Gamesync.GamesyncClient(channel);
        var seat = SessionTestRooms.SeatOf(await SessionTestRooms.CreateAsync(channel, host.Host));
        var link = await SessionTestSeat.OpenAsync(channel, seat);
        await gamesync.WriteDocumentsAsync(new WriteDocumentsRequest
        {
            WriteOperations =
            {
                new WriteOperation { UpdateDocument = Update("docs/box/a", Fields(("x", new Value { IntegerValue = 1 }))) },
                new WriteOperation { UpdateDocument = Update("docs/box/b/c", Fields(("y", new Value { IntegerValue = 2 }))) },
            },
        }, link);

        var read = await gamesync.ReadDocumentsAsync(new ReadDocumentsRequest { Documents = { "docs/box/a", "docs/box/none" } }, link);
        Assert.NotNull(read.ReadTime);
        Assert.Equal(1, read.Results[0].Found.Fields.Fields["x"].IntegerValue);
        Assert.Equal(string.Empty, Assert.Single(read.Results[1].Found.Fields.Fields).Value.StringValue);

        var documents = await gamesync.ListDocumentsAsync(new ListDocumentsRequest { Parent = "docs/box" }, link);
        Assert.Equal("docs/box/a", Assert.Single(documents.Documents).Name);
        var sessions = await gamesync.ListDocumentsAsync(new ListDocumentsRequest { Parent = "docs/__us" }, link);
        Assert.Equal("docs/__us/" + seat.UserSessionId, Assert.Single(sessions.Documents).Name);

        var inner = await gamesync.QueryCollectionIdsAsync(new QueryCollectionIdsRequest { Document = "docs/box/b" }, link);
        Assert.Equal("c", Assert.Single(inner.CollectionIds));
        var outer = await gamesync.QueryCollectionIdsAsync(new QueryCollectionIdsRequest { Document = "docs" }, link);
        Assert.Equal("box", Assert.Single(outer.CollectionIds));
    }

    [Fact]
    public async Task LazyWrites_Transactions_AndCreateRound_AreAccepted()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var gamesync = new Gamesync.GamesyncClient(channel);
        var seat = SessionTestRooms.SeatOf(await SessionTestRooms.CreateAsync(channel, host.Host));
        var link = await SessionTestSeat.OpenAsync(channel, seat);

        var lazy = await gamesync.LazyWriteDocumentsAsync(new LazyWriteDocumentsRequest
        {
            LazyWriteConfig = "default",
            WriteOperations = { new LazyWriteOperation { MergeDocument = new MergeDocumentRequest { Document = new Document { Name = "docs/lazy", Fields = Fields(("a", new Value { IntegerValue = 1 })) } } } },
        }, link);
        Assert.NotNull(lazy.CommitTime);
        Assert.Equal(1, (await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = "docs/lazy" }, link)).Fields.Fields["a"].IntegerValue);

        var begin = await gamesync.BeginTransactionAsync(new BeginTransactionRequest(), link);
        Assert.Equal(16, begin.Transaction.Length);
        var commit = await gamesync.CommitTransactionAsync(new CommitTransactionRequest
        {
            Transaction = begin.Transaction,
            WriteOperations = { new WriteOperation { UpdateDocument = Update("docs/lazy", Fields(("b", new Value { IntegerValue = 2 }))) } },
        }, link);
        Assert.Single(commit.WriteResults);
        var stored = await gamesync.GetDocumentAsync(new GetDocumentRequest { Name = "docs/lazy" }, link);
        Assert.Equal(1, stored.Fields.Fields["a"].IntegerValue);
        Assert.Equal(2, stored.Fields.Fields["b"].IntegerValue);
        Assert.NotNull(await gamesync.RollbackTransactionAsync(new RollbackTransactionRequest { Transaction = begin.Transaction }, link));

        // Назначение раунда неизвестно: ответ повторяет запрос.
        var round = new Round { Unk1 = "r1", Unk2 = "r2", Fields = new MapValue { Fields = { ["k"] = Text("v") } } };
        var echoed = await gamesync.CreateRoundAsync(new CreateRoundRequest { Round = round }, link);
        Assert.Equal("r1", echoed.Unk1);
        Assert.Equal("r2", echoed.Unk2);
        Assert.Equal("v", echoed.Fields.Fields["k"].StringValue);
        Assert.Empty(echoed.Unk4);
    }
}
