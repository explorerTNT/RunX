using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Nn.Npln.Errdetails;
using Nn.Npln.Ugcstore.V1;
using static RunX.NplnTests.Content.ContentTestValues;

namespace RunX.NplnTests.Content;

/// <summary>Чтение документов игрока через ugcstore глазами консоли.</summary>
public sealed class UgcstoreReadTests
{
    private const string Record = "services/Hammer/users/{0}/UserAttribute/Data";

    [Fact]
    public async Task GetDocument_ForMissingDocument_AnswersNotFoundWithDetailAfterHeaders()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var path = string.Format(CultureInfo.InvariantCulture, Record, user);

        using var call = new Ugcstore.UgcstoreClient(channel).GetDocumentAsync(
            new GetDocumentRequest { Name = CurrentDocuments + path },
            NplnTestServer.CallerMetadata(token, user));

        // Заголовки приходят раньше статуса: игра ждёт их перед ответом «не найдено».
        Assert.Equal("Unary", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var exception = await Assert.ThrowsAsync<RpcException>(async () => await call);
        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        Assert.Equal("NotFound. reason: \"Document:\"" + path + "\" Not Found", exception.Status.Detail);
        var detail = NplnTestServer.ErrorDetail(exception);
        Assert.Equal(NError.DetailCodeTypeOneofCase.NotFoundDetailCode, detail?.DetailCodeTypeCase);
        Assert.Equal(NError.Types.NotFoundDetailCode.NotFoundGeneric, detail?.NotFoundDetailCode);
        Assert.Matches("^[0-9a-f]{32}$", detail?.TraceId);
    }

    [Fact]
    public async Task GetDocument_AfterCommit_ReturnsDocumentUnderRealTenant()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = string.Format(CultureInfo.InvariantCulture, Record, user);
        await ugc.CommitDocumentsAsync(Commit(Update(path, ("total_participants", Number(0)), ("mode", Text("regular")))), metadata);

        var document = await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + path }, metadata);

        Assert.Equal(DocumentName(path), document.Name);
        Assert.Equal(0, document.Fields.Fields["total_participants"].IntegerValue);
        Assert.Equal("regular", document.Fields.Fields["mode"].StringValue);
        Assert.NotNull(document.CreateTime);
        Assert.Equal(document.CreateTime, document.UpdateTime);
    }

    [Fact]
    public async Task GetDocument_WithReadMask_KeepsOnlyMaskedFields()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = string.Format(CultureInfo.InvariantCulture, Record, user);
        await ugc.CommitDocumentsAsync(Commit(Update(path, ("a", Number(1)), ("b", Number(2)), ("c", Number(3)))), metadata);

        var only = await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + path, ReadMask = new FieldMask { Paths = { "fields.b", "name" } } }, metadata);
        Assert.Equal("b", Assert.Single(only.Fields.Fields.Keys));
        Assert.Equal(2, only.Fields.Fields["b"].IntegerValue);

        var serviceOnly = await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + path, ReadMask = new FieldMask { Paths = { "update_time" } } }, metadata);
        Assert.Empty(serviceOnly.Fields.Fields);

        var whole = await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + path, ReadMask = new FieldMask { Paths = { "fields" } } }, metadata);
        Assert.Equal(3, whole.Fields.Fields.Count);
    }

    [Fact]
    public async Task GetDocument_WithoutToken_IsUnauthenticated()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        using var channel = server.CreateChannel();

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await new Ugcstore.UgcstoreClient(channel).GetDocumentAsync(new GetDocumentRequest(), NplnTestServer.TenantMetadata()));

        Assert.Equal(StatusCode.Unauthenticated, exception.StatusCode);
        Assert.Equal(NError.Types.UnauthenticatedDetailCode.UnauthenticatedTokenInvalid, NplnTestServer.ErrorDetail(exception)?.UnauthenticatedDetailCode);
    }

    [Fact]
    public async Task BulkGetDocuments_StreamsFoundAndMissingInRequestOrder()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = string.Format(CultureInfo.InvariantCulture, Record, user);
        await ugc.CommitDocumentsAsync(Commit(Update(path, ("v", Number(1)))), metadata);

        using var call = ugc.BulkGetDocuments(new BulkGetDocumentsRequest
        {
            Parent = CurrentDocuments,
            Names = { CurrentDocuments + "missing/one", CurrentDocuments + path, CurrentDocuments + "missing/two" },
        }, metadata);
        var responses = await ReadAllAsync(call.ResponseStream);

        Assert.Equal(3, responses.Count);
        Assert.Equal(BulkGetDocumentsResponse.ResultOneofCase.Missing, responses[0].ResultCase);
        Assert.Equal(CurrentDocuments + "missing/one", responses[0].Missing);
        Assert.Equal(BulkGetDocumentsResponse.ResultOneofCase.Found, responses[1].ResultCase);
        Assert.Equal(DocumentName(path), responses[1].Found.Name);
        Assert.NotNull(responses[1].ReadTime);
        Assert.Equal(CurrentDocuments + "missing/two", responses[2].Missing);
    }

    [Fact]
    public async Task RunQuery_WithoutMatches_AnswersOnceWithReadTimeOnly()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var metadata = NplnTestServer.CallerMetadata(token, user);

        using var call = new Ugcstore.UgcstoreClient(channel).RunQuery(new RunQueryRequest
        {
            Parent = CurrentDocuments + "users/" + user,
            StructuredQuery = new StructuredQuery { From = { new StructuredQuery.Types.CollectionSelector { CollectionId = "rewards" } } },
        }, metadata);
        var responses = await ReadAllAsync(call.ResponseStream);

        var response = Assert.Single(responses);
        Assert.Null(response.Document);
        Assert.Equal(0, response.SkippedResults);
        Assert.NotNull(response.ReadTime);
    }

    [Fact]
    public async Task RunQuery_FiltersOrdersSkipsOffsetAndProjects()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var rewards = "users/" + user + "/rewards/";
        await ugc.CommitDocumentsAsync(Commit(
            Update(rewards + "a", ("RewardId", Number(3)), ("Note", Text("third"))),
            Update(rewards + "b", ("RewardId", Number(1))),
            Update(rewards + "c", ("RewardId", Number(2)))), metadata);

        using var call = ugc.RunQuery(new RunQueryRequest
        {
            Parent = CurrentDocuments + "users/" + user,
            StructuredQuery = new StructuredQuery
            {
                From = { new StructuredQuery.Types.CollectionSelector { CollectionId = "rewards" } },
                Where = new StructuredQuery.Types.Filter
                {
                    FieldFilter = new StructuredQuery.Types.FieldFilter
                    {
                        Field = new() { FieldPath = "RewardId" },
                        Op = StructuredQuery.Types.FieldFilter.Types.Operator.GreaterThanOrEqual,
                        Value = Number(2),
                    },
                },
                OrderBy = { new StructuredQuery.Types.Order { Field = new() { FieldPath = "RewardId" }, Direction = StructuredQuery.Types.Order.Types.Direction.Descending } },
                Offset = 1,
                Select = new StructuredQuery.Types.Projection { Fields = { new StructuredQuery.Types.FieldReference { FieldPath = "RewardId" } } },
            },
        }, metadata);
        var responses = await ReadAllAsync(call.ResponseStream);

        var response = Assert.Single(responses);
        Assert.Equal(1, response.SkippedResults);
        Assert.Equal(DocumentName(rewards + "c"), response.Document.Name);
        Assert.Equal("RewardId", Assert.Single(response.Document.Fields.Fields.Keys));
        Assert.Equal(2, response.Document.Fields.Fields["RewardId"].IntegerValue);
    }

    [Fact]
    public async Task RunQuery_WithoutCollectionAndParent_IsInvalidArgument()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();

        // Запрос без коллекции и без родителя не именует ни одной коллекции: весь магазин сразу не отдаётся.
        using var call = new Ugcstore.UgcstoreClient(channel).RunQuery(new RunQueryRequest(), NplnTestServer.CallerMetadata(token, user));
        var exception = await Assert.ThrowsAsync<RpcException>(() => ReadAllAsync(call.ResponseStream));

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
    }

    [Fact]
    public async Task RunQuery_UnderForeignTenant_IsInvalidArgument()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();

        using var call = new Ugcstore.UgcstoreClient(channel).RunQuery(
            new RunQueryRequest { Parent = "tenants/t-other/documents", StructuredQuery = new StructuredQuery() },
            NplnTestServer.CallerMetadata(token, user));
        var exception = await Assert.ThrowsAsync<RpcException>(async () => await ReadAllAsync(call.ResponseStream));

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        Assert.Equal(NError.Types.InvalidArgumentDetailCode.InvalidArgumentGeneric, NplnTestServer.ErrorDetail(exception)?.InvalidArgumentDetailCode);
    }
}
