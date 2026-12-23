using Grpc.Core;
using Nn.Npln.Errdetails;
using Nn.Npln.Toyohr.V1;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain;
using static RunX.NplnTests.Content.ContentTestValues;

namespace RunX.NplnTests.Content;

/// <summary>Испытания, измерения силы и теги отрядов GameRecord глазами консоли.</summary>
public sealed class GameRecordServiceTests
{
    [Fact]
    public async Task CreateBankaraChallenge_ReturnsDefaultsAndSentFields()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var records = new GameRecord.GameRecordClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);

        var challenge = await records.CreateBankaraChallengeAsync(new CreateBankaraChallengeRequest
        {
            Parent = NplnNames.CurrentTenant + "/users/current",
            BankaraChallenge = new BankaraChallenge { Name = NplnTestServer.TenantResource + "/users/current/bankaraChallenges/ch-1", Fields = Map(("rule", Number(1))) },
        }, metadata);

        var path = "services/GameRecord/users/" + user + "/BankaraChallenges/ch-1";
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + user + "/bankaraChallenges/ch-1", challenge.Name);
        Assert.Equal(DocumentName(path), challenge.Document);
        Assert.Equal(1, challenge.Fields.Fields["rule"].IntegerValue);
        Assert.Equal(0, challenge.Fields.Fields["win_count"].IntegerValue);
        Assert.Equal(1, challenge.Fields.Fields["state"].IntegerValue);
        Assert.Equal(challenge.CreateTime, challenge.UpdateTime);
        Assert.Equal(1, (await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + path }, metadata)).Fields.Fields["rule"].IntegerValue);
    }

    [Fact]
    public async Task CreateFestPowerMeasurement_ReturnsFestDefaults()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();

        var measurement = await new GameRecord.GameRecordClient(channel).CreateFestPowerMeasurementAsync(
            new CreateFestPowerMeasurementRequest { Parent = NplnNames.CurrentTenant }, NplnTestServer.CallerMetadata(token, user));

        Assert.StartsWith(NplnTestServer.TenantResource + "/users/" + user + "/festPowerMeasurements/", measurement.Name);
        Assert.Equal(1500, measurement.Fields.Fields["fest_power_rate"].DoubleValue);
        Assert.Equal(0, measurement.Fields.Fields["fest_power_battle_num"].IntegerValue);
        Assert.Equal(DocumentName("services/GameRecord/users/" + user + "/FestPowerMeasurements/" + NplnNames.LastSegment(measurement.Name)), measurement.Document);
    }

    [Fact]
    public async Task PreparePowerMeasurements_ReturnStableDocumentsWithNeutralDefaults()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var records = new GameRecord.GameRecordClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);

        var bankara = await records.PrepareBankaraPowerMeasurementAsync(new PrepareBankaraPowerMeasurementRequest { Rule = 2 }, metadata);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + user + "/bankaraPowerMeasurements/" + user + "_2", bankara.Measurement.Name);
        Assert.Equal(1500, bankara.Measurement.Fields.Fields["bankara_power_rate"].DoubleValue);
        Assert.True(bankara.Measurement.Fields.Fields["bankara_power_is_initial"].BooleanValue);

        var league = await records.PrepareLeaguePowerMeasurementAsync(
            new PrepareLeaguePowerMeasurementRequest { Tag = NplnTestServer.TenantResource + "/tags/tag-abc", Rule = 1, LeagueSchedule = "tenants/x/leagueSchedules/chal-1" }, metadata);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + user + "/leaguePowerMeasurements/chal-1_tag-abc_1", league.Measurement.Name);
        Assert.Equal(1500, league.Measurement.Fields.Fields["league_power_rate"].DoubleValue);

        var weapon = await records.PrepareWeaponPowerMeasurementAsync(new PrepareWeaponPowerMeasurementRequest { WeaponId = 40 }, metadata);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + user + "/weaponPowerMeasurements/40", weapon.Measurement.Name);
        Assert.Equal(40, weapon.Measurement.Fields.Fields["weapon_id"].IntegerValue);
        Assert.Equal(1500, weapon.Measurement.Fields.Fields["highest_power"].DoubleValue);

        // Повторная подготовка возвращает тот же документ, а не создаёт новый.
        var again = await records.PrepareWeaponPowerMeasurementAsync(new PrepareWeaponPowerMeasurementRequest { WeaponId = 40 }, metadata);
        Assert.Equal(weapon.Measurement.UpdateTime, again.Measurement.UpdateTime);
        var path = "services/GameRecord/users/" + user + "/WeaponPowerMeasurement/40";
        Assert.Equal(weapon.Measurement.UpdateTime, (await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + path }, metadata)).UpdateTime);
    }

    [Fact]
    public async Task Tags_PrepareInitializeAndReadByName()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var records = new GameRecord.GameRecordClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var member = NplnTestServer.TenantResource + "/users/" + user;

        var prepared = await records.PrepareTagAsync(new PrepareTagRequest { Tenant = NplnNames.CurrentTenant, Users = { member, NplnNames.CurrentTenant + "/users/current" } }, metadata);

        Assert.StartsWith(NplnTestServer.TenantResource + "/tags/tag-", prepared.Tag.Name);
        Assert.Equal(new[] { member }, prepared.Tag.Users);

        await records.InitializeTagAsync(new InitializeTagRequest { Tenant = NplnNames.CurrentTenant, Users = { member }, LeagueSchedule = "chal-1", GameRule = 1 }, metadata);
        var selected = await records.SelectTagsAsync(new SelectTagsRequest { Tenant = NplnNames.CurrentTenant, User = member }, metadata);
        Assert.Equal(new SelectTagsResponse(), selected);

        Assert.Equal(new GetTagResponse(), await records.GetTagAsync(new GetTagRequest { Name = prepared.Tag.Name }, metadata));
        var unknown = await Assert.ThrowsAsync<RpcException>(async () => await records.GetTagAsync(new GetTagRequest { Name = NplnTestServer.TenantResource + "/tags/tag-missing" }, metadata));
        Assert.Equal(StatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("NotFound. reason: \"Tag:\"" + NplnTestServer.TenantResource + "/tags/tag-missing\" Not Found", unknown.Status.Detail);
        Assert.Equal(NError.Types.NotFoundDetailCode.NotFoundGeneric, NplnTestServer.ErrorDetail(unknown)?.NotFoundDetailCode);
    }
}
