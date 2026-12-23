using System.Globalization;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Nn.Npln.Errdetails;
using Nn.Npln.Ugcstore.V1;
using static RunX.NplnTests.Content.ContentTestValues;

namespace RunX.NplnTests.Content;

/// <summary>Фиксация документов глазами консоли: запись, маска, преобразования, атомарность и право записи.</summary>
public sealed class UgcstoreCommitTests
{
    private const string Record = "services/Hammer/users/{0}/UserAttribute/Data";

    [Fact]
    public async Task CommitDocuments_MaskedUpdate_ChangesOnlyMaskedFields()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = string.Format(CultureInfo.InvariantCulture, Record, user);
        await ugc.CommitDocumentsAsync(Commit(Update(path, ("a", Number(1)), ("b", Number(2)))), metadata);

        var masked = new WriteOperation
        {
            UpdateDocument = new UpdateDocumentRequest
            {
                Document = new Document { Name = CurrentDocuments + path, Fields = Map(("a", Number(9)), ("b", Number(7))) },
                UpdateMask = new FieldMask { Paths = { "fields.b" } },
            },
        };
        var response = await ugc.CommitDocumentsAsync(Commit(masked), metadata);

        Assert.Single(response.WriteResults);
        Assert.Equal(response.CommitTime, response.WriteResults[0].UpdateTime);
        var document = await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + path }, metadata);
        Assert.Equal(1, document.Fields.Fields["a"].IntegerValue);
        Assert.Equal(7, document.Fields.Fields["b"].IntegerValue);
    }

    [Fact]
    public async Task CommitDocuments_TransformIncrementsIntegerAndReportsResults()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = string.Format(CultureInfo.InvariantCulture, Record, user);
        await ugc.CommitDocumentsAsync(Commit(Update(path, ("a", Number(1)))), metadata);
        var transform = new WriteOperation
        {
            TransformDocument = new TransformDocumentRequest
            {
                Name = CurrentDocuments + path,
                FieldTransforms =
                {
                    new FieldTransform { FieldPath = "a", Increment = Number(5) },
                    new FieldTransform { FieldPath = "stamp", SetServerValue = ServerValueType.RequestTime },
                },
            },
        };

        var response = await ugc.CommitDocumentsAsync(Commit(transform), metadata);

        // Целое остаётся целым, а время запроса записывается моментом.
        Assert.Equal(6, response.WriteResults[0].TransformResults[0].IntegerValue);
        Assert.Equal(Nn.Npln.Common.Value.ValueTypeOneofCase.TimestampValue, response.WriteResults[0].TransformResults[1].ValueTypeCase);
        var document = await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + path }, metadata);
        Assert.Equal(6, document.Fields.Fields["a"].IntegerValue);
        Assert.Equal(Nn.Npln.Common.Value.ValueTypeOneofCase.TimestampValue, document.Fields.Fields["stamp"].ValueTypeCase);
    }

    [Fact]
    public async Task CommitDocuments_WhenAnyOperationFails_ChangesNothing()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var first = string.Format(CultureInfo.InvariantCulture, Record, user);
        var second = "users/" + user + "/rewards/one";
        var conditioned = new WriteOperation
        {
            UpdateDocument = new UpdateDocumentRequest
            {
                Document = new Document { Name = CurrentDocuments + second, Fields = Map(("v", Number(1))) },
                CurrentDocument = new Precondition { Exists = true },
            },
        };

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await ugc.CommitDocumentsAsync(Commit(Update(first, ("v", Number(1))), conditioned), metadata));

        // Условие «существует» на отсутствующем документе отвечает NotFound с подробностью, как отсутствующий документ.
        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        Assert.Equal("NotFound. reason: \"Document:\"precondition\" Not Found", exception.Status.Detail);
        Assert.Equal(NError.Types.NotFoundDetailCode.NotFoundGeneric, NplnTestServer.ErrorDetail(exception)?.NotFoundDetailCode);

        using var check = ugc.BulkGetDocuments(new BulkGetDocumentsRequest { Names = { CurrentDocuments + first, CurrentDocuments + second } }, metadata);
        Assert.All(await ReadAllAsync(check.ResponseStream), response => Assert.Equal(BulkGetDocumentsResponse.ResultOneofCase.Missing, response.ResultCase));
    }

    [Fact]
    public async Task CommitDocuments_WithStaleUpdateTime_IsFailedPrecondition()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = string.Format(CultureInfo.InvariantCulture, Record, user);
        await ugc.CommitDocumentsAsync(Commit(Update(path, ("v", Number(1)))), metadata);
        var stale = (await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + path }, metadata)).UpdateTime;
        await ugc.CommitDocumentsAsync(Commit(Update(path, ("v", Number(2)))), metadata);
        var staleWrite = new WriteOperation
        {
            UpdateDocument = new UpdateDocumentRequest
            {
                Document = new Document { Name = CurrentDocuments + path, Fields = Map(("v", Number(3))) },
                CurrentDocument = new Precondition { UpdateTime = stale },
            },
        };

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await ugc.CommitDocumentsAsync(Commit(staleWrite), metadata));

        Assert.Equal(StatusCode.FailedPrecondition, exception.StatusCode);
        Assert.Equal(NError.Types.FailedPreconditionDetailCode.FailedPreconditionGeneric, NplnTestServer.ErrorDetail(exception)?.FailedPreconditionDetailCode);
        Assert.Equal(2, (await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + path }, metadata)).Fields.Fields["v"].IntegerValue);
    }

    [Fact]
    public async Task CommitDocuments_OnAnotherPlayersPath_IsPermissionDenied()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        var other = await ContentTestPlayer.SignInAsync(server);
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var foreign = string.Format(CultureInfo.InvariantCulture, Record, other.UserName);

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await ugc.CommitDocumentsAsync(Commit(Update(foreign, ("v", Number(1)))), metadata));

        Assert.Equal(StatusCode.PermissionDenied, exception.StatusCode);
        Assert.Equal(NError.Types.PermissionDeniedDetailCode.PermissionDeniedGeneric, NplnTestServer.ErrorDetail(exception)?.PermissionDeniedDetailCode);

        using var check = ugc.BulkGetDocuments(new BulkGetDocumentsRequest { Names = { CurrentDocuments + foreign } }, NplnTestServer.CallerMetadata(other.AccessToken, other.UserName));
        Assert.Equal(BulkGetDocumentsResponse.ResultOneofCase.Missing, Assert.Single(await ReadAllAsync(check.ResponseStream)).ResultCase);
    }

    [Fact]
    public async Task CommitDocuments_OnPathNamingTwoPlayers_IsPermissionDenied()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        var other = await ContentTestPlayer.SignInAsync(server);
        using var channel = server.CreateChannel();
        var path = "services/shared/users/" + user + "/refs/users/" + other.UserName + "/y";

        // Каждый сегмент users/{id} пути обязан называть вызывающего: чужой сегмент где угодно в пути закрывает запись.
        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await new Ugcstore.UgcstoreClient(channel).CommitDocumentsAsync(Commit(Update(path, ("v", Number(1)))), NplnTestServer.CallerMetadata(token, user)));

        Assert.Equal(StatusCode.PermissionDenied, exception.StatusCode);
    }

    [Fact]
    public async Task CommitDocuments_DeleteRemovesDocument()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = string.Format(CultureInfo.InvariantCulture, Record, user);
        await ugc.CommitDocumentsAsync(Commit(Update(path, ("v", Number(1)))), metadata);

        await ugc.CommitDocumentsAsync(Commit(Delete(path)), metadata);

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + path }, metadata));
        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
    }

    [Fact]
    public async Task CommitDocuments_UnsetAttachmentOfAbsentDocument_IsAccepted()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = "users/" + user + "/sideOrder/results";
        var unset = new WriteOperation { UnsetAttachment = new UnsetAttachmentRequest { Parent = CurrentDocuments + path, Force = false } };

        var response = await ugc.CommitDocumentsAsync(Commit(unset), metadata);

        // Снять отсутствующее вложение не ошибка: игра делает это при сохранении Side Order.
        Assert.Single(response.WriteResults);
        var exception = await Assert.ThrowsAsync<RpcException>(async () => await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + path }, metadata));
        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
    }

    [Fact]
    public async Task CommitDocuments_WithTooManyOperations_IsInvalidArgument()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var operations = Enumerable.Range(0, 101).Select(index => Update("users/" + user + "/bulk/" + index, ("v", Number(index)))).ToArray();

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await new Ugcstore.UgcstoreClient(channel).CommitDocumentsAsync(Commit(operations), metadata));

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        Assert.Equal(NError.Types.InvalidArgumentDetailCode.InvalidArgumentGeneric, NplnTestServer.ErrorDetail(exception)?.InvalidArgumentDetailCode);
    }

    [Fact]
    public async Task CommitDocuments_WithForeignTenantName_IsInvalidArgument()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var foreign = new WriteOperation
        {
            UpdateDocument = new UpdateDocumentRequest { Document = new Document { Name = "tenants/t-other/documents/users/" + user + "/orders/order", Fields = Map() } },
        };

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await
            new Ugcstore.UgcstoreClient(channel).CommitDocumentsAsync(Commit(foreign), NplnTestServer.CallerMetadata(token, user)));

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
    }
}
