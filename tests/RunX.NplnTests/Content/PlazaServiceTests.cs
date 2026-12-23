using Grpc.Core;
using Nn.Npln.Errdetails;
using Nn.Npln.Toyohr.V1;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain;
using static RunX.NplnTests.Content.ContentTestValues;

namespace RunX.NplnTests.Content;

/// <summary>Площадь: шкафчики, рисунки и колоды, и голоса «Свежо!» глазами консоли.</summary>
public sealed class PlazaServiceTests
{
    private const string LockerPost = "services/toyohr/interfaces/locker/lockerPosts/11111111-2222-3333-4444-555555555555";
    private const string DeckPost = "services/toyohr/interfaces/canola/deckPosts/11111111-2222-3333-4444-888888888888";
    private const string DeckPost2 = "services/toyohr/interfaces/canola/deckPosts/11111111-2222-3333-4444-999999999999";

    [Fact]
    public async Task RegisterAndSelect_ListPublishedDocumentsOfTheirKind()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var lockers = new Locker.LockerClient(channel);
        var canola = new Canola.CanolaClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);

        // Игра опрашивает список каждые 8 секунд, пока не получит ответ: пустой список тоже ответ.
        Assert.Empty((await lockers.SelectDocumentsAsync(new SelectDocumentsRequest { Tenant = NplnNames.CurrentTenant, Type = "lockerPosts" }, metadata)).Documents);

        await ugc.CommitDocumentsAsync(Commit(Update(LockerPost, ("Color", Number(3))), Update(DeckPost, ("Card", Number(7)))), metadata);
        await ugc.CommitDocumentsAsync(Commit(Update(DeckPost2, ("Card", Number(8)))), metadata);
        await lockers.RegisterDocumentAsync(new LockerRegisterDocumentRequest { Name = DocumentName(LockerPost) }, metadata);
        await canola.RegisterDocumentAsync(new CanolaRegisterDocumentRequest { Name = DocumentName(DeckPost), TweetId = "tw-1" }, metadata);
        await canola.RegisterDocumentAsync(new CanolaRegisterDocumentRequest { Name = DocumentName(DeckPost2), TweetId = "tw-2" }, metadata);

        var lockersList = await lockers.SelectDocumentsAsync(
            new SelectDocumentsRequest { Tenant = NplnNames.CurrentTenant, Type = "lockerPosts", Params = Map(("limit", Number(10))) }, metadata);
        Assert.Equal(DocumentName(LockerPost), Assert.Single(lockersList.Documents).Name);
        Assert.Equal(3, lockersList.Documents[0].Fields.Fields["Color"].IntegerValue);

        // Каждый сервис перечисляет только свои виды публикаций.
        Assert.Empty((await lockers.SelectDocumentsAsync(new SelectDocumentsRequest { Type = "photoPosts" }, metadata)).Documents);
        var decks = await canola.SelectDocumentsAsync(new SelectDocumentsRequest { Type = "deckPosts" }, metadata);
        Assert.Equal(2, decks.Documents.Count);
        Assert.Empty((await canola.SelectDocumentsAsync(new SelectDocumentsRequest { Type = "picturePosts" }, metadata)).Documents);

        // Параметр limit уменьшает список: самая свежая публикация остаётся первой.
        var limited = await canola.SelectDocumentsAsync(new SelectDocumentsRequest { Type = "deckPosts", Params = Map(("limit", Number(1))) }, metadata);
        Assert.Equal(DocumentName(DeckPost2), Assert.Single(limited.Documents).Name);
    }

    [Fact]
    public async Task FreshVotes_CountEachPlayerOnce_AndMirrorIntoDocument()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        var other = await ContentTestPlayer.SignInAsync(server);
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var lockers = new Locker.LockerClient(channel);
        var canola = new Canola.CanolaClient(channel);
        var mine = NplnTestServer.CallerMetadata(token, user);
        var theirs = NplnTestServer.CallerMetadata(other.AccessToken, other.UserName);
        await ugc.CommitDocumentsAsync(Commit(Update(LockerPost)), mine);

        Assert.Equal(new IkasuDocumentResponse(), await lockers.IkasuDocumentAsync(new IkasuDocumentRequest { Name = DocumentName(LockerPost) }, theirs));
        Assert.Equal(new IkasuDocumentResponse(), await canola.IkasuDocumentAsync(new IkasuDocumentRequest { Name = DocumentName(LockerPost) }, mine));
        Assert.Equal(new IkasuDocumentResponse(), await lockers.IkasuDocumentAsync(new IkasuDocumentRequest { Name = DocumentName(LockerPost) }, theirs));

        // Два игрока, два голоса: повторный голос того же игрока не считается.
        var document = await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + LockerPost }, mine);
        Assert.Equal(2, document.Fields.Fields["IkasuNum"].IntegerValue);
    }

    [Fact]
    public async Task PlazaPostBelongsToFirstWriter_OthersCannotPublishOrOverwrite()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        var other = await ContentTestPlayer.SignInAsync(server);
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var lockers = new Locker.LockerClient(channel);
        var mine = NplnTestServer.CallerMetadata(token, user);
        var theirs = NplnTestServer.CallerMetadata(other.AccessToken, other.UserName);
        await ugc.CommitDocumentsAsync(Commit(Update(LockerPost, ("Color", Number(3)))), mine);

        var overwrite = await Assert.ThrowsAsync<RpcException>(async () => await ugc.CommitDocumentsAsync(Commit(Update(LockerPost, ("Color", Number(9)))), theirs));
        Assert.Equal(StatusCode.PermissionDenied, overwrite.StatusCode);
        var publish = await Assert.ThrowsAsync<RpcException>(async () => await lockers.RegisterDocumentAsync(new LockerRegisterDocumentRequest { Name = DocumentName(LockerPost) }, theirs));
        Assert.Equal(StatusCode.PermissionDenied, publish.StatusCode);

        Assert.Equal(new LockerRegisterDocumentResponse(), await lockers.RegisterDocumentAsync(new LockerRegisterDocumentRequest { Name = DocumentName(LockerPost) }, mine));
        Assert.Equal(3, (await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + LockerPost }, mine)).Fields.Fields["Color"].IntegerValue);
    }

    [Fact]
    public async Task MissingDocuments_AnswerNotFound()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var lockers = new Locker.LockerClient(channel);
        var canola = new Canola.CanolaClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var missing = DocumentName(LockerPost);

        var vote = await Assert.ThrowsAsync<RpcException>(async () => await lockers.IkasuDocumentAsync(new IkasuDocumentRequest { Name = missing }, metadata));
        Assert.Equal(StatusCode.NotFound, vote.StatusCode);
        Assert.Equal("NotFound. reason: \"Document:\"" + missing + "\" Not Found", vote.Status.Detail);
        var register = await Assert.ThrowsAsync<RpcException>(async () => await canola.RegisterDocumentAsync(new CanolaRegisterDocumentRequest { Name = missing }, metadata));
        Assert.Equal(StatusCode.NotFound, register.StatusCode);
    }

    [Fact]
    public async Task SelectDocuments_WithoutToken_IsUnauthenticated()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        using var channel = server.CreateChannel();

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await new Canola.CanolaClient(channel).SelectDocumentsAsync(new SelectDocumentsRequest(), NplnTestServer.TenantMetadata()));

        Assert.Equal(StatusCode.Unauthenticated, exception.StatusCode);
    }
}
