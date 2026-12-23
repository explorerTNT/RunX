using Grpc.Core;
using Nn.Npln.Errdetails;
using PlayerReport = Nn.Npln.Toyohr.V1.Report;
using PlayerReportRequest = Nn.Npln.Toyohr.V1.CreateReportRequest;
using Nn.Npln.Toyohr.V1;
using Nn.Npln.Ugcstore.V1;
using static RunX.NplnTests.Content.ContentTestValues;

namespace RunX.NplnTests.Content;

/// <summary>Screening: нарушения и жалобы на игроков, жалобы на контент.</summary>
public sealed class ScreeningServiceTests
{
    private const string Snapshots = "services/toyohr/interfaces/userscreening/users/{0}/";

    [Fact]
    public async Task GetViolation_AlwaysAnswersNotFoundAfterHeaders()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var name = NplnTestServer.TenantResource + "/users/" + user + "/violations/current";

        using var call = new UserScreening.UserScreeningClient(channel).GetViolationAsync(new GetViolationRequest { Name = name }, NplnTestServer.CallerMetadata(token, user));

        // Успешный ответ без сообщения игра превращает в нарушение с пустым именем и падает,
        // поэтому нарушений нет всегда отвечает NotFound, и только после заголовков.
        Assert.Equal("Unary", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var exception = await Assert.ThrowsAsync<RpcException>(async () => await call);
        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        Assert.Equal("NotFound. reason: \"Violation:\"" + name + "\" Not Found", exception.Status.Detail);
        Assert.Equal(NError.Types.NotFoundDetailCode.NotFoundGeneric, NplnTestServer.ErrorDetail(exception)?.NotFoundDetailCode);
    }

    [Fact]
    public async Task CreateReport_ReturnsReportWithServerName()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var report = new PlayerReport { Category = "CHEATING", Reason = "test", ScreeningTargetType = "PLAYER", ScreeningTarget = NplnTestServer.TenantResource + "/users/" + user, Weight = 1.5 };

        var created = await new UserScreening.UserScreeningClient(channel).CreateReportAsync(new PlayerReportRequest { Parent = NplnTestServer.TenantResource, Report = report }, metadata);

        Assert.Matches("^" + NplnTestServer.TenantResource + "/reports/[0-9a-f-]{36}$", created.Name);
        Assert.Equal("CHEATING", created.Category);
        Assert.Equal(1.5, created.Weight);
        Assert.True(created.CreateTime is not null && created.CreateTime.Seconds > 0);

        var content = await new Screening.ScreeningClient(channel).CreateReportAsync(new Nn.Npln.Ugcstore.V1.CreateReportRequest
        {
            Report = new Nn.Npln.Ugcstore.V1.Report { Category = "OFFENSIVE", Reason = "drawing", ScreeningTarget = DocumentName("services/toyohr/interfaces/canola/picturePosts/x") },
        }, metadata);
        Assert.Matches("^" + NplnTestServer.TenantResource + "/reports/[0-9a-f-]{36}$", content.Name);
        Assert.Equal("OFFENSIVE", content.Category);
    }

    [Fact]
    public async Task CreateReport_TooLarge_IsInvalidArgument()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await
            new UserScreening.UserScreeningClient(channel).CreateReportAsync(
                new PlayerReportRequest { Report = new PlayerReport { Reason = new string('x', 20_000) } },
                NplnTestServer.CallerMetadata(token, user)));

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
    }

    [Fact]
    public async Task SelectSnapshot_ReturnsLatestSnapshotOrNotFound()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var screening = new UserScreening.UserScreeningClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var prefix = string.Format(System.Globalization.CultureInfo.InvariantCulture, Snapshots, user);
        var target = NplnTestServer.TenantResource + "/users/" + user;

        var missing = await Assert.ThrowsAsync<RpcException>(async () => await screening.SelectSnapshotAsync(new SelectSnapshotRequest { User = target }, metadata));
        Assert.Equal(StatusCode.NotFound, missing.StatusCode);
        Assert.Equal("NotFound. reason: \"Snapshot:\"" + target + "/snapshots\" Not Found", missing.Status.Detail);

        await ugc.CommitDocumentsAsync(Commit(Update(prefix + "old", ("string_value", Text("stale")), ("language", Text("en-US")))), metadata);
        await ugc.CommitDocumentsAsync(Commit(Update(prefix + "snap-2", ("string_value", Text("fresh")), ("language", Text("ru-RU")))), metadata);

        var snapshot = await screening.SelectSnapshotAsync(new SelectSnapshotRequest { User = target }, metadata);

        Assert.Equal(target + "/snapshots/snap-2", snapshot.Name);
        Assert.Equal("fresh", snapshot.StringValue);
        Assert.Equal("ru-RU", snapshot.Language);
    }
}
