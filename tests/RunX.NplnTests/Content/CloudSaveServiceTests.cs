using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Nn.Npln.Errdetails;
using Nn.Npln.Toyohr.V1;
using Nn.Npln.Common;
using Google.Protobuf;
using RunX.Npln;
using RunX.Npln.Domain;
using static RunX.NplnTests.Content.ContentTestValues;

namespace RunX.NplnTests.Content;

/// <summary>Облачное сохранение глазами консоли.</summary>
public sealed class CloudSaveServiceTests
{
    private const string CurrentRecord = "tenants/current/saveRecords/current";

    private static SaveRecord Patch(params (string Key, Value Value)[] fields) => new() { SaveData = Map(fields) };

    private static Value Nested(params (string Key, Value Value)[] fields) => new() { MapValue = Map(fields) };

    [Fact]
    public async Task GetSaveRecord_ForPlayerWithoutRecord_IsNotFoundAfterHeaders()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();

        using var call = new CloudSave.CloudSaveClient(channel).GetSaveRecordAsync(new GetSaveRecordRequest { Name = CurrentRecord }, NplnTestServer.CallerMetadata(token, user));

        // Заголовки раньше статуса: после них игра уходит на экраны первого запуска.
        Assert.Equal("Unary", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var exception = await Assert.ThrowsAsync<RpcException>(async () => await call);
        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        Assert.Equal("NotFound. reason: \"SaveRecord:\"" + CurrentRecord + "\" Not Found", exception.Status.Detail);
        Assert.Equal(NError.Types.NotFoundDetailCode.NotFoundGeneric, NplnTestServer.ErrorDetail(exception)?.NotFoundDetailCode);
    }

    [Fact]
    public async Task CreateSaveRecord_AddsStarterProgressAndNameTag()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var saves = new CloudSave.CloudSaveClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);

        var created = await saves.CreateSaveRecordAsync(new CreateSaveRecordRequest
        {
            Parent = NplnNames.CurrentTenant + "/users/current",
            SaveRecord = Patch(("Money", Number(100)), ("LobbyVersus", Nested(("Other", Flag(true))))),
        }, metadata);

        Assert.Equal(NplnTestServer.TenantResource + "/saveRecords/" + user, created.Name);
        Assert.Equal(100, created.SaveData.Fields["Money"].IntegerValue);
        // Стартовый уровень 4: PlayerRank с нуля даёт 3, опыт уровня обнулён, три лицензии за три уровня.
        Assert.Equal(3, created.SaveData.Fields["PlayerRank"].IntegerValue);
        Assert.Equal(0, created.SaveData.Fields["PlayerRankExp"].IntegerValue);
        Assert.Equal(3, created.SaveData.Fields["WeaponLicense"].IntegerValue);
        Assert.Matches("^[0-9]{4}$", created.SaveData.Fields["Identifier"].StringValue);
        var lobby = created.SaveData.Fields["LobbyVersus"].MapValue;
        Assert.True(lobby.Fields["IsWatchedAfterFirstBattle"].BooleanValue);
        Assert.True(lobby.Fields["Other"].BooleanValue);
        Assert.False(lobby.Fields.ContainsKey("IsWatchedUnlockBankaraMatch"));
        Assert.Equal(created.CreateTime, created.UpdateTime);
    }

    [Fact]
    public async Task CreateSaveRecord_WhenRecordExists_IsAlreadyExists()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var saves = new CloudSave.CloudSaveClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        await saves.CreateSaveRecordAsync(new CreateSaveRecordRequest { SaveRecord = Patch(("Money", Number(1))) }, metadata);

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await saves.CreateSaveRecordAsync(new CreateSaveRecordRequest(), metadata));

        Assert.Equal(StatusCode.AlreadyExists, exception.StatusCode);
        Assert.Equal(NError.Types.AlreadyExistsDetailCode.AlreadyExistsGeneric, NplnTestServer.ErrorDetail(exception)?.AlreadyExistsDetailCode);
    }

    [Fact]
    public async Task WriteSaveRecord_MergesMapsReplacesScalarsAndStoresEmptyArrayAsNull()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var saves = new CloudSave.CloudSaveClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        await saves.CreateSaveRecordAsync(new CreateSaveRecordRequest
        {
            SaveRecord = Patch(("Money", Number(100)), ("Title", Text("old")), ("LobbyVersus", Nested(("IsWatchedAfterFirstBattle", Flag(true))))),
        }, metadata);

        var written = await saves.WriteSaveRecordAsync(new WriteSaveRecordRequest
        {
            Name = CurrentRecord,
            SaveEventType = ".../VersusReward",
            SaveRecord = Patch(("Money", Number(250)), ("Title", Text("new")), ("LobbyVersus", Nested(("IsX", Flag(true)))), ("Tags", new Value { ArrayValue = new ArrayValue() })),
        }, metadata);

        Assert.NotNull(written.Timestamp);
        var record = await saves.GetSaveRecordAsync(new GetSaveRecordRequest { Name = CurrentRecord }, metadata);
        Assert.Equal(250, record.SaveData.Fields["Money"].IntegerValue);
        Assert.Equal("new", record.SaveData.Fields["Title"].StringValue);
        // Словари сливаются на каждой глубине: флаг от создания и новый флаг живут вместе.
        var lobby = record.SaveData.Fields["LobbyVersus"].MapValue;
        Assert.True(lobby.Fields["IsWatchedAfterFirstBattle"].BooleanValue);
        Assert.True(lobby.Fields["IsX"].BooleanValue);
        // Прочие поля от создания не затронуты частичной записью.
        Assert.Equal(3, record.SaveData.Fields["PlayerRank"].IntegerValue);
        Assert.Equal(Value.ValueTypeOneofCase.NullValue, record.SaveData.Fields["Tags"].ValueTypeCase);
        Assert.Equal(written.Timestamp, record.UpdateTime);
    }

    [Fact]
    public async Task WriteSaveRecord_ReturnsGrowingUpdateTimeAndAcceptsStaleOne()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var saves = new CloudSave.CloudSaveClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var created = await saves.CreateSaveRecordAsync(new CreateSaveRecordRequest { SaveRecord = Patch(("Money", Number(1))) }, metadata);

        // Игра присылает update_time прошлого ответа обратно.
        var second = await saves.WriteSaveRecordAsync(new WriteSaveRecordRequest { Name = CurrentRecord, UpdateTime = created.UpdateTime, SaveRecord = Patch(("Money", Number(2))) }, metadata);
        Assert.True(second.Timestamp.Seconds > 0);
        Assert.True(second.Timestamp.ToDateTimeOffset() >= created.UpdateTime.ToDateTimeOffset());

        // Устаревшее update_time не отвергается: ответ настоящего сервера на него не измерен.
        var third = await saves.WriteSaveRecordAsync(new WriteSaveRecordRequest { Name = CurrentRecord, UpdateTime = created.UpdateTime, SaveRecord = Patch(("Money", Number(3))) }, metadata);
        Assert.True(third.Timestamp.ToDateTimeOffset() > second.Timestamp.ToDateTimeOffset());
        Assert.Equal(3, (await saves.GetSaveRecordAsync(new GetSaveRecordRequest { Name = CurrentRecord }, metadata)).SaveData.Fields["Money"].IntegerValue);
    }

    [Fact]
    public async Task WriteSaveRecord_WithoutRecord_IsNotFound()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await new CloudSave.CloudSaveClient(channel).WriteSaveRecordAsync(
            new WriteSaveRecordRequest { Name = CurrentRecord, SaveRecord = Patch() },
            NplnTestServer.CallerMetadata(token, user)));

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        Assert.Equal(NError.Types.NotFoundDetailCode.NotFoundGeneric, NplnTestServer.ErrorDetail(exception)?.NotFoundDetailCode);
    }

    [Fact]
    public async Task GetSaveRecord_DoesNotLowerExistingProgress()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var saves = new CloudSave.CloudSaveClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        await saves.CreateSaveRecordAsync(new CreateSaveRecordRequest
        {
            SaveRecord = Patch(("PlayerRank", Number(20)), ("PlayerRankExp", Number(77)), ("WeaponLicense", Number(45)), ("Identifier", Text("1234"))),
        }, metadata);

        var record = await saves.GetSaveRecordAsync(new GetSaveRecordRequest { Name = CurrentRecord }, metadata);

        // Существующее сохранение не понижается, и четырёхзначный идентификатор в нём сохраняется.
        Assert.Equal(20, record.SaveData.Fields["PlayerRank"].IntegerValue);
        Assert.Equal(77, record.SaveData.Fields["PlayerRankExp"].IntegerValue);
        Assert.Equal(45, record.SaveData.Fields["WeaponLicense"].IntegerValue);
        Assert.Equal("1234", record.SaveData.Fields["Identifier"].StringValue);
    }

    [Fact]
    public async Task GetSaveRecord_WithStarterLevelTen_RaisesRankAndUnlocksRanked()
    {
        await using var server = await NplnTestServer.StartAsync(
            services =>
            {
                services.AddSingleton(new NplnOptions { StarterLevel = 10 });
                ContentSetup.Services(services);
            },
            ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var saves = new CloudSave.CloudSaveClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);

        var record = await saves.CreateSaveRecordAsync(new CreateSaveRecordRequest { SaveRecord = Patch(("Money", Number(1))) }, metadata);

        // Уровень 10 хранится как ранг 9 и открывает ранговые битвы.
        Assert.Equal(9, record.SaveData.Fields["PlayerRank"].IntegerValue);
        Assert.Equal(9, record.SaveData.Fields["WeaponLicense"].IntegerValue);
        var lobby = record.SaveData.Fields["LobbyVersus"].MapValue;
        Assert.True(lobby.Fields["IsWatchedUnlockBankaraMatch"].BooleanValue);
        Assert.True(lobby.Fields["IsWatchedAfterFirstBattle"].BooleanValue);
    }

    [Fact]
    public async Task ValidateSaveRecord_IsAccepted()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();

        var response = await new CloudSave.CloudSaveClient(channel).ValidateSaveRecordAsync(new ValidateSaveRecordRequest { Name = CurrentRecord }, NplnTestServer.CallerMetadata(token, user));

        Assert.Equal(new ValidateSaveRecordResponse(), response);
    }

    [Fact]
    public async Task ChangeUserName_ReturnsNameTagAndStoresName()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var saves = new CloudSave.CloudSaveClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        var created = await saves.CreateSaveRecordAsync(new CreateSaveRecordRequest { SaveRecord = Patch(("Money", Number(1))) }, metadata);

        var renamed = await saves.ChangeUserNameAsync(new ChangeUserNameRequest { SaveRecord = CurrentRecord, UserName = "Кальмар", LanguageCode = ByteString.CopyFrom("ru"u8.ToArray()) }, metadata);

        // Идентификатор игроку присваивает сервер, и он не меняется от смены имени.
        Assert.Equal(created.SaveData.Fields["Identifier"].StringValue, renamed.Identifier);
        Assert.Matches("^[0-9]{4}$", renamed.Identifier);
        Assert.Equal(renamed.Timestamp1, renamed.Timestamp2);
        var record = await saves.GetSaveRecordAsync(new GetSaveRecordRequest { Name = CurrentRecord }, metadata);
        Assert.Equal("Кальмар", record.SaveData.Fields["UserName"].StringValue);
        Assert.Equal(renamed.Timestamp1, record.UpdateTime);
    }

    [Fact]
    public async Task DeleteSaveRecord_MakesRecordNotFound()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        var (token, user) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var saves = new CloudSave.CloudSaveClient(channel);
        var metadata = NplnTestServer.CallerMetadata(token, user);
        await saves.CreateSaveRecordAsync(new CreateSaveRecordRequest { SaveRecord = Patch(("Money", Number(1))) }, metadata);

        await saves.DeleteSaveRecordAsync(new DeleteSaveRecordRequest { Name = CurrentRecord }, metadata);

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await saves.GetSaveRecordAsync(new GetSaveRecordRequest { Name = CurrentRecord }, metadata));
        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
    }

    [Fact]
    public async Task WriteSaveRecord_WithoutToken_IsUnauthenticated()
    {
        await using var server = await NplnTestServer.StartAsync(ContentSetup.Services, ContentSetup.App);
        using var channel = server.CreateChannel();

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await
            new CloudSave.CloudSaveClient(channel).WriteSaveRecordAsync(new WriteSaveRecordRequest(), NplnTestServer.TenantMetadata()));

        Assert.Equal(StatusCode.Unauthenticated, exception.StatusCode);
    }
}
