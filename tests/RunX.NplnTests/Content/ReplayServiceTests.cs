using System.Globalization;
using Grpc.Core;
using Nn.Npln.Errdetails;
using Nn.Npln.Toyohr.V1;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain;
using static RunX.NplnTests.Content.ContentTestValues;

namespace RunX.NplnTests.Content;

/// <summary>Коды повторов битвы глазами консоли.</summary>
public sealed class ReplayServiceTests
{
    private const string Replay = "services/GameRecord/users/{0}/VsReplays/rep-001";

    [Fact]
    public async Task RegisterDocument_WithoutDocumentOrByAnotherPlayer_IsRefused()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        var other = await ContentTestPlayer.SignInAsync(server);
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var replays = new Replay.ReplayClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = string.Format(CultureInfo.InvariantCulture, Replay, user);

        var missing = await Assert.ThrowsAsync<RpcException>(async () => await replays.RegisterDocumentAsync(new ReplayRegisterDocumentRequest { Name = CurrentDocuments + path }, metadata));
        Assert.Equal(StatusCode.NotFound, missing.StatusCode);
        Assert.Equal("NotFound. reason: \"Document:\"" + CurrentDocuments + path + "\" Not Found", missing.Status.Detail);

        await ugc.CommitDocumentsAsync(Commit(Update(path, ("battle_id", Text("b-1")), ("stage", Number(5)))), metadata);
        var foreign = await Assert.ThrowsAsync<RpcException>(async () => await replays.RegisterDocumentAsync(
            new ReplayRegisterDocumentRequest { Name = CurrentDocuments + path }, NplnTestServer.CallerMetadata(other.AccessToken, other.UserName)));
        Assert.Equal(StatusCode.PermissionDenied, foreign.StatusCode);
    }

    [Fact]
    public async Task RegisterAndResolve_ShareCodeTypedWithHyphens()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        var other = await ContentTestPlayer.SignInAsync(server);
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var replays = new Replay.ReplayClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = string.Format(CultureInfo.InvariantCulture, Replay, user);
        await ugc.CommitDocumentsAsync(Commit(Update(path, ("battle_id", Text("b-1")), ("stage", Number(5)))), metadata);

        var registered = await replays.RegisterDocumentAsync(new ReplayRegisterDocumentRequest { Name = CurrentDocuments + path }, metadata);

        // Код повтора 16 знаков и начинается с R, как их вводит игрок.
        var code = NplnNames.LastSegment(registered.Code.Name);
        Assert.Matches("^R[0-9A-HJKMNP-Z]{15}$", code);
        Assert.Equal(NplnTestServer.TenantResource + "/replayCodes/" + code, registered.Code.Name);
        Assert.Equal(DocumentName(path), registered.Code.Document);
        Assert.True(registered.Code.Timestamp is not null && registered.Code.Timestamp.Seconds > 0);

        // Игрок вводит код группами по четыре знака, строчными буквами; читать его может любой игрок.
        var typed = code[..4] + "-" + code[4..8] + "-" + code[8..12] + "-" + code[12..];
        var resolved = await replays.ResolveReplayCodeAsync(
            new ResolveReplayCodeRequest { Name = NplnNames.CurrentTenant + "/replayCodes/" + typed.ToLowerInvariant() },
            NplnTestServer.CallerMetadata(other.AccessToken, other.UserName));
        Assert.Equal(DocumentName(path), resolved.Document.Name);
        Assert.Equal("b-1", resolved.Document.Fields.Fields["battle_id"].StringValue);

        var unknown = await Assert.ThrowsAsync<RpcException>(async () => await replays.ResolveReplayCodeAsync(
            new ResolveReplayCodeRequest { Name = "R000000000000000" }, NplnTestServer.CallerMetadata(other.AccessToken, other.UserName)));
        Assert.Equal(StatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("NotFound. reason: \"ReplayCode:\"R000000000000000\" Not Found", unknown.Status.Detail);
    }

    [Fact]
    public async Task FulfillReservations_AnswersEmptyListWithTimestamp()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();

        var response = await new Replay.ReplayClient(channel).FulfillReservationsAsync(
            new FulfillReservationsRequest { User = NplnNames.CurrentTenant + "/users/current" }, NplnTestServer.CallerMetadata(token, user));

        // Бронирования повторам никто не создаёт: ответ пустой, но корректной формы.
        Assert.Empty(response.Document);
        Assert.True(response.Timestamp is not null && response.Timestamp.Seconds > 0);
    }
}
