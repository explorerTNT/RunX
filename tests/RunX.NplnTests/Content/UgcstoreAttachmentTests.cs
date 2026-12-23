using System.Globalization;
using Google.Protobuf;
using Grpc.Core;
using Nn.Npln.Errdetails;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain;
using static RunX.NplnTests.Content.ContentTestValues;

namespace RunX.NplnTests.Content;

/// <summary>
/// Адреса вложений и короткие имена документов. Адреса загрузки и скачивания сервер не выдаёт:
/// у каркаса нет HTTP-маршрута для передачи файлов, и вызовы честно отказывают.
/// </summary>
public sealed class UgcstoreAttachmentTests
{
    private const string Record = "services/Hammer/users/{0}/UserAttribute/Data";

    [Fact]
    public async Task IssueUploadUri_IsUnimplemented()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await ugc.IssueUploadUriAsync(new IssueUploadUriRequest { Tenant = NplnNames.CurrentTenant }, metadata));
        Assert.Equal(StatusCode.Unimplemented, exception.StatusCode);
        Assert.Equal(NError.Types.UnimplementedDetailCode.UnimplementedGeneric, NplnTestServer.ErrorDetail(exception)?.UnimplementedDetailCode);

        var resumable = await Assert.ThrowsAsync<RpcException>(async () => await ugc.IssueUploadUriAsync(new IssueUploadUriRequest { Tenant = NplnNames.CurrentTenant, Resumable = true }, metadata));
        Assert.Equal(StatusCode.Unimplemented, resumable.StatusCode);

        var foreign = await Assert.ThrowsAsync<RpcException>(async () => await ugc.IssueUploadUriAsync(new IssueUploadUriRequest { Tenant = "tenants/t-other" }, metadata));
        Assert.Equal(StatusCode.InvalidArgument, foreign.StatusCode);
    }

    [Fact]
    public async Task UgcScreening_IssueUploadUri_IsUnimplemented()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await
            new Screening.ScreeningClient(channel).IssueUploadUriAsync(new IssueUploadUriRequest { Tenant = NplnNames.CurrentTenant }, NplnTestServer.CallerMetadata(token, user)));

        Assert.Equal(StatusCode.Unimplemented, exception.StatusCode);
    }

    [Fact]
    public async Task IssueAttachmentUri_WithoutAttachment_IsNotFound()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var path = string.Format(CultureInfo.InvariantCulture, Record, user);

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await
            new Ugcstore.UgcstoreClient(channel).IssueAttachmentUriAsync(new IssueAttachmentUriRequest { Parent = CurrentDocuments + path }, NplnTestServer.CallerMetadata(token, user)));

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        Assert.Equal("NotFound. reason: \"Attachment:\"" + path + "\" Not Found", exception.Status.Detail);
    }

    [Fact]
    public async Task IssueAttachmentUri_WithAttachment_HonestlyRefusesToServeIt()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = string.Format(CultureInfo.InvariantCulture, Record, user);
        var set = new WriteOperation
        {
            SetAttachment = new SetAttachmentRequest
            {
                Parent = CurrentDocuments + path,
                Body = ByteString.CopyFrom("ink"u8.ToArray()),
                MimeType = "image/png",
                Exists = false,
            },
        };
        await ugc.CommitDocumentsAsync(Commit(Update(path, ("v", Number(1))), set), metadata);

        // Вложение записано в фиксации (оно в теле запроса), но скачать его этот сервер не отдаёт.
        var exception = await Assert.ThrowsAsync<RpcException>(async () => await ugc.IssueAttachmentUriAsync(new IssueAttachmentUriRequest { Parent = CurrentDocuments + path }, metadata));
        Assert.Equal(StatusCode.Unimplemented, exception.StatusCode);
        Assert.Equal(NError.Types.UnimplementedDetailCode.UnimplementedGeneric, NplnTestServer.ErrorDetail(exception)?.UnimplementedDetailCode);

        using var bulk = ugc.BulkIssueAttachmentUri(metadata);
        await bulk.RequestStream.WriteAsync(new IssueAttachmentUriRequest { Parent = CurrentDocuments + path });
        await bulk.RequestStream.WriteAsync(new IssueAttachmentUriRequest { Parent = CurrentDocuments + "users/" + user + "/without/attachment" });
        await bulk.RequestStream.CompleteAsync();
        var responses = await ReadAllAsync(bulk.ResponseStream);
        Assert.Equal(2, responses.Count);
        Assert.All(responses, response => Assert.Equal(string.Empty, response.Uri));

        var dropped = await ugc.CommitDocumentsAsync(Commit(new WriteOperation { UnsetAttachment = new UnsetAttachmentRequest { Parent = CurrentDocuments + path } }), metadata);
        Assert.Single(dropped.WriteResults);
        var missing = await Assert.ThrowsAsync<RpcException>(async () => await ugc.IssueAttachmentUriAsync(new IssueAttachmentUriRequest { Parent = CurrentDocuments + path }, metadata));
        Assert.Equal(StatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task DocumentShortAliases_AreStableAndReadableByCode()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = string.Format(CultureInfo.InvariantCulture, Record, user);

        var missing = await Assert.ThrowsAsync<RpcException>(async () => await ugc.CreateDocumentShortAliasAsync(
            new CreateDocumentShortAliasRequest { Parent = NplnNames.CurrentTenant, DocumentShortAlias = new DocumentShortAlias { Document = CurrentDocuments + path, Scope = "tenant" } }, metadata));
        Assert.Equal(StatusCode.NotFound, missing.StatusCode);
        Assert.Equal("NotFound. reason: \"Document:\"" + path + "\" Not Found", missing.Status.Detail);

        await ugc.CommitDocumentsAsync(Commit(Update(path, ("v", Number(1)))), metadata);
        var created = await ugc.CreateDocumentShortAliasAsync(
            new CreateDocumentShortAliasRequest { Parent = NplnNames.CurrentTenant, DocumentShortAlias = new DocumentShortAlias { Document = CurrentDocuments + path, Scope = "tenant" } }, metadata);

        var code = NplnNames.LastSegment(created.Name);
        Assert.Matches("^[0-9A-HJKMNP-Z]{16}$", code);
        Assert.Matches("^" + System.Text.RegularExpressions.Regex.Escape(NplnTestServer.TenantResource) + "/documentShortAliases/[0-9A-HJKMNP-Z]{16}$", created.Name);
        Assert.Equal(DocumentName(path), created.Document);
        Assert.Equal("tenant", created.Scope);

        var again = await ugc.CreateDocumentShortAliasAsync(
            new CreateDocumentShortAliasRequest { DocumentShortAlias = new DocumentShortAlias { Document = CurrentDocuments + path } }, metadata);
        Assert.Equal(created.Name, again.Name);

        var found = await ugc.GetDocumentShortAliasAsync(new GetDocumentShortAliasRequest { Name = created.Name.ToLowerInvariant() }, metadata);
        Assert.Equal(DocumentName(path), found.Document);

        var unknown = await Assert.ThrowsAsync<RpcException>(async () => await ugc.GetDocumentShortAliasAsync(new GetDocumentShortAliasRequest { Name = NplnTestServer.TenantResource + "/documentShortAliases/AAAAAAAAAAAAAAAA" }, metadata));
        Assert.Equal(StatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("NotFound. reason: \"DocumentShortAlias:\"" + NplnTestServer.TenantResource + "/documentShortAliases/AAAAAAAAAAAAAAAA\" Not Found", unknown.Status.Detail);

        var bulk = await ugc.BulkGetDocumentShortAliasesAsync(new BulkGetDocumentShortAliasesRequest
        {
            Requests = { new GetDocumentShortAliasRequest { Name = created.Name }, new GetDocumentShortAliasRequest { Name = "AAAAAAAAAAAAAAAA" } },
        }, metadata);
        Assert.Equal(BulkGetDocumentShortAliasesResult.ResultOneofCase.Found, bulk.Results[0].ResultCase);
        Assert.Equal(DocumentName(path), bulk.Results[0].Found.Document);
        Assert.Equal(BulkGetDocumentShortAliasesResult.ResultOneofCase.Missing, bulk.Results[1].ResultCase);
        Assert.Equal("AAAAAAAAAAAAAAAA", bulk.Results[1].Missing);
    }

    [Fact]
    public async Task CreateDocumentShortAlias_OnAnotherPlayersDocument_IsPermissionDenied()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        var other = await ContentTestPlayer.SignInAsync(server);
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var path = string.Format(CultureInfo.InvariantCulture, Record, user);
        await ugc.CommitDocumentsAsync(Commit(Update(path, ("v", Number(1)))), NplnTestServer.CallerMetadata(token, user));

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await ugc.CreateDocumentShortAliasAsync(
            new CreateDocumentShortAliasRequest { DocumentShortAlias = new DocumentShortAlias { Document = CurrentDocuments + path } },
            NplnTestServer.CallerMetadata(other.AccessToken, other.UserName)));

        Assert.Equal(StatusCode.PermissionDenied, exception.StatusCode);
    }
}
