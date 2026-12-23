using System.Globalization;
using Grpc.Core;
using Nn.Npln.Toyohr.V1;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain;
using static RunX.NplnTests.Content.ContentTestValues;

namespace RunX.NplnTests.Content;

/// <summary>Атрибуты игрока GameRecord глазами консоли: инициализация после NotFound чтения и сброс ранга.</summary>
public sealed class GameRecordAttributeTests
{
    private const string Versus = "services/GameRecord/users/{0}/VsUserAttribute/Data";
    private const string Coop = "services/GameRecord/users/{0}/CoopUserAttribute/Data";

    private static string Of(string pattern, string user) => string.Format(CultureInfo.InvariantCulture, pattern, user);

    [Fact]
    public async Task InitializeAttributes_AfterNotFoundRead_CreatesAttributesTheNextReadFinds()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var records = new GameRecord.GameRecordClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = Of(Versus, user);

        // Игра приходит в InitializeAttributes после NotFound чтения атрибутов.
        var missing = await Assert.ThrowsAsync<RpcException>(async () => await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + path }, metadata));
        Assert.Equal(StatusCode.NotFound, missing.StatusCode);

        var response = await records.InitializeAttributesAsync(new InitializeAttributesRequest
        {
            User = NplnTestServer.TenantResource + "/users/current",
            InitializeType = "VsUserAttribute",
            InitialVs = new InitializeAttributesRequest.Types.InitialVs { SeasonId = 7, InitialRate = 1234.5 },
        }, metadata);

        Assert.Equal(7, response.Attributes.Fields["season_id"].IntegerValue);
        Assert.Equal(0, response.Attributes.Fields["udemae"].IntegerValue);
        Assert.False(response.Attributes.Fields["is_udemae_reset"].BooleanValue);
        Assert.True(response.Attributes.Fields["mmr_initialized_tw"].BooleanValue);
        Assert.Equal(1234.5, response.Attributes.Fields["mmr_rate_tw"].DoubleValue);
        Assert.Equal(350, response.Attributes.Fields["mmr_rd_tw"].DoubleValue);
        Assert.Equal(0.06, response.Attributes.Fields["mmr_vol_tw"].DoubleValue);
        Assert.False(response.Attributes.Fields.ContainsKey("mmr_initialized_ar"));
        Assert.Equal(DocumentName(path), response.Document);

        var stored = await ugc.GetDocumentAsync(new GetDocumentRequest { Name = CurrentDocuments + path }, metadata);
        Assert.Equal(7, stored.Fields.Fields["season_id"].IntegerValue);
        Assert.Equal(1234.5, stored.Fields.Fields["mmr_rate_tw"].DoubleValue);
    }

    [Fact]
    public async Task InitializeAttributes_Repeated_KeepsProgressAndAddsNewRule()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var records = new GameRecord.GameRecordClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = Of(Versus, user);
        await records.InitializeAttributesAsync(new InitializeAttributesRequest
        {
            InitialVs = new InitializeAttributesRequest.Types.InitialVs { SeasonId = 17, InitialRate = 1234.5 },
        }, metadata);
        var progress = new WriteOperation
        {
            UpdateDocument = new UpdateDocumentRequest
            {
                Document = new Document { Name = CurrentDocuments + path, Fields = Map(("udemae_point", Number(347))) },
                UpdateMask = new Google.Protobuf.WellKnownTypes.FieldMask { Paths = { "udemae_point" } },
            },
        };
        await ugc.CommitDocumentsAsync(Commit(progress), metadata);

        var response = await records.InitializeAttributesAsync(new InitializeAttributesRequest { Area = new InitializeAttributesRequest.Types.Area() }, metadata);

        // Существующий ранг и рейтинг turf war переживают повторную инициализацию, новое правило получает свои значения.
        Assert.Equal(347, response.Attributes.Fields["udemae_point"].IntegerValue);
        Assert.Equal(1234.5, response.Attributes.Fields["mmr_rate_tw"].DoubleValue);
        Assert.True(response.Attributes.Fields["mmr_initialized_ar"].BooleanValue);
        Assert.Equal(1500, response.Attributes.Fields["mmr_rate_ar"].DoubleValue);
        // Сезон всегда берётся из запроса, а без него назначается сезон по умолчанию.
        Assert.Equal(1, response.Attributes.Fields["season_id"].IntegerValue);
    }

    [Fact]
    public async Task InitializeAttributes_WithXRuleAndNewSeason_AddsXPowerFields()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var records = new GameRecord.GameRecordClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);

        var response = await records.InitializeAttributesAsync(new InitializeAttributesRequest
        {
            NewSeason = new InitializeAttributesRequest.Types.NewSeason { SeasonId = 18 },
            XPowerArea = new InitializeAttributesRequest.Types.XPowerArea(),
            Lift = new InitializeAttributesRequest.Types.Lift(),
        }, metadata);

        Assert.Equal(18, response.Attributes.Fields["season_id"].IntegerValue);
        Assert.True(response.Attributes.Fields["x_power_initialized_ar"].BooleanValue);
        Assert.Equal(2000, response.Attributes.Fields["x_power_ar"].DoubleValue);
        Assert.Equal(0, response.Attributes.Fields["battle_count_solo_x_ar"].IntegerValue);
        Assert.True(response.Attributes.Fields["mmr_initialized_lf"].BooleanValue);
        Assert.False(response.Attributes.Fields.ContainsKey("x_power_initialized_lf"));
    }

    [Fact]
    public async Task InitializeAttributes_WithoutSeason_UsesDefaultSeason()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();

        var response = await new GameRecord.GameRecordClient(channel).InitializeAttributesAsync(new InitializeAttributesRequest(), NplnTestServer.CallerMetadata(token, user));

        Assert.Equal(1, response.Attributes.Fields["season_id"].IntegerValue);
        Assert.Equal(DocumentName(Of(Versus, user)), response.Document);
    }

    [Fact]
    public async Task InitializeAttributes_WithInvalidRate_IsInvalidArgument()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var records = new GameRecord.GameRecordClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);

        foreach (var rate in new[] { double.NaN, double.PositiveInfinity, double.MaxValue })
        {
            var exception = await Assert.ThrowsAsync<RpcException>(async () => await records.InitializeAttributesAsync(
                new InitializeAttributesRequest { InitialVs = new InitializeAttributesRequest.Types.InitialVs { InitialRate = rate } }, metadata));
            Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        }
    }

    [Fact]
    public async Task InitializeAttributes_ForCoop_ReturnsCoopAttributes()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var records = new GameRecord.GameRecordClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);

        var first = await records.InitializeAttributesAsync(new InitializeAttributesRequest { InitialCoop = new InitializeAttributesRequest.Types.InitialCoop() }, metadata);

        Assert.Equal(DocumentName(Of(Coop, user)), first.Document);
        Assert.Equal(string.Empty, first.Attributes.Fields["shift_id"].StringValue);
        Assert.Equal(string.Empty, first.Attributes.Fields["limited_shift_id"].StringValue);
        Assert.Equal(0, first.Attributes.Fields["mm_disable_limit"].IntegerValue);
        Assert.Equal(0, first.Attributes.Fields["total_grade_point"].IntegerValue);
        Assert.Equal(0, first.Attributes.Fields["smell"].IntegerValue);

        var second = await records.InitializeAttributesAsync(new InitializeAttributesRequest
        {
            CoopShift = new InitializeAttributesRequest.Types.CoopShift { ShiftId = "20261223090000" },
            CoopGrade = new InitializeAttributesRequest.Types.CoopGrade { TotalGradePoint = 40 },
        }, metadata);

        // Названные запросом смена и очки рейтинга заменяют хранимые.
        Assert.Equal("20261223090000", second.Attributes.Fields["shift_id"].StringValue);
        Assert.Equal(40, second.Attributes.Fields["total_grade_point"].IntegerValue);
        Assert.Equal(0, second.Attributes.Fields["smell"].IntegerValue);
    }

    [Fact]
    public async Task ResetUdemae_DropsToBFloorAndKeepsOtherFields()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var ugc = new Ugcstore.UgcstoreClient(channel);
        var records = new GameRecord.GameRecordClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var path = Of(Versus, user);
        await records.InitializeAttributesAsync(new InitializeAttributesRequest
        {
            InitialVs = new InitializeAttributesRequest.Types.InitialVs { SeasonId = 12, InitialRate = 1400 },
        }, metadata);
        var ranked = new WriteOperation
        {
            UpdateDocument = new UpdateDocumentRequest
            {
                Document = new Document { Name = CurrentDocuments + path, Fields = Map(("udemae", Number(12)), ("udemae_point", Number(88))) },
                UpdateMask = new Google.Protobuf.WellKnownTypes.FieldMask { Paths = { "udemae", "udemae_point" } },
            },
        };
        await ugc.CommitDocumentsAsync(Commit(ranked), metadata);

        var reset = await records.ResetUdemaeAsync(new ResetUdemaeRequest { SeasonId = 19 }, metadata);

        Assert.Equal(3, reset.Udemae);
        Assert.Equal(3, reset.Attributes.Fields["udemae"].IntegerValue);
        Assert.Equal(19, reset.Attributes.Fields["season_id"].IntegerValue);
        Assert.Equal(0, reset.Attributes.Fields["udemae_point"].IntegerValue);
        Assert.True(reset.Attributes.Fields["is_udemae_reset"].BooleanValue);
        Assert.Equal(1400, reset.Attributes.Fields["mmr_rate_tw"].DoubleValue);
        Assert.Equal(DocumentName(path), reset.Document);
    }

}
