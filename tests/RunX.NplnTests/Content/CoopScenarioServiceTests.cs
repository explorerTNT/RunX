using Grpc.Core;
using Nn.Npln.Errdetails;
using Nn.Npln.Toyohr.V1;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain;
using static RunX.NplnTests.Content.ContentTestValues;

namespace RunX.NplnTests.Content;

/// <summary>Коды сценариев Salmon Run глазами консоли.</summary>
public sealed class CoopScenarioServiceTests
{
    private const string Scenario = "users/{0}/coopScenarios/shift-1";

    [Fact]
    public async Task RegisterDocument_WithoutDocument_IsNotFound()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var name = DocumentName(string.Format(System.Globalization.CultureInfo.InvariantCulture, Scenario, user));

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await
            new CoopScenario.CoopScenarioClient(channel).RegisterDocumentAsync(new CoopScenarioRegisterDocumentRequest { Name = name }, NplnTestServer.CallerMetadata(token, user)));

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        Assert.Equal("NotFound. reason: \"Document:\"" + name + "\" Not Found", exception.Status.Detail);
    }

    [Fact]
    public async Task RegisterAndResolve_ShareOneStableCode()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var scenarios = new CoopScenario.CoopScenarioClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = string.Format(System.Globalization.CultureInfo.InvariantCulture, Scenario, user);
        await ugc.CommitDocumentsAsync(Commit(Update(path, ("wave", Number(3)), ("boss", Text("SakelienGiant")))), metadata);

        var registered = await scenarios.RegisterDocumentAsync(new CoopScenarioRegisterDocumentRequest { Name = CurrentDocuments + path }, metadata);

        // Код 16 знаков без I и O, чтобы его нельзя было прочесть двояко, и он один на документ.
        var code = NplnNames.LastSegment(registered.Code.Name);
        Assert.Matches("^[0-9A-HJKMNP-Z]{16}$", code);
        Assert.Equal(NplnTestServer.TenantResource + "/coopScenarioCodes/" + code, registered.Code.Name);
        var again = await scenarios.RegisterDocumentAsync(new CoopScenarioRegisterDocumentRequest { Name = CurrentDocuments + path }, metadata);
        Assert.Equal(registered.Code.Name, again.Code.Name);

        // Игрок вводит код вручную: строчными буквами и с пробелом.
        var resolved = await scenarios.ResolveCoopScenarioCodeAsync(new ResolveCoopScenarioCodeRequest { Name = NplnTestServer.TenantResource + "/coopScenarioCodes/" + code.ToLowerInvariant() }, metadata);
        Assert.Equal(DocumentName(path), resolved.Document.Name);
        Assert.Equal(3, resolved.Document.Fields.Fields["wave"].IntegerValue);
        Assert.Equal("SakelienGiant", resolved.Document.Fields.Fields["boss"].StringValue);
    }

    [Fact]
    public async Task ResolveCoopScenarioCode_ForUnknownCode_IsNotFound()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var name = NplnTestServer.TenantResource + "/coopScenarioCodes/AAAAAAAAAAAAAAAA";

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await
            new CoopScenario.CoopScenarioClient(channel).ResolveCoopScenarioCodeAsync(new ResolveCoopScenarioCodeRequest { Name = name }, NplnTestServer.CallerMetadata(token, user)));

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        Assert.Equal("NotFound. reason: \"CoopScenarioCode:\"" + name + "\" Not Found", exception.Status.Detail);
        Assert.Equal(NError.Types.NotFoundDetailCode.NotFoundGeneric, NplnTestServer.ErrorDetail(exception)?.NotFoundDetailCode);
    }
}
