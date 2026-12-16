using System.Text.Json;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServices.Domain;
using RunX.Identity.Domain;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Снимок пользователей устройства, изменение пользователя консолью, канал уведомлений
/// и загрузка изображения: снимок никогда не сообщает об удалении, изменение понимает
/// JSON Merge Patch и JSON Patch и не трогает служебные поля, канал хранится целиком.
/// </summary>
public sealed class ConsoleServicesBaasUserTests
{
    private static readonly SystemConsoleDigest Digest = new();

    [Fact]
    public void Snapshot_ReturnsSameIdentifiersAndNobodyDeleted()
    {
        var body = JsonDocument.Parse("{\"userIds\":[\"0123456789abcdef\",\"aaaaaaaaaaaaaaaa\",\"not-an-id\"]}").RootElement;

        var userIds = BaasSnapshot.ReadUserIds(body);
        var response = BaasSnapshot.Persistent(userIds);

        Assert.Equal(["0123456789abcdef", "aaaaaaaaaaaaaaaa", "not-an-id"], userIds);
        Assert.Empty((string[])response["deletedUserIds"]);
        Assert.Same(userIds, response["persistentUserIds"]);
    }

    [Fact]
    public void Snapshot_AcceptsEmptyList()
    {
        var response = BaasSnapshot.Persistent(BaasSnapshot.ReadUserIds(JsonDocument.Parse("{\"userIds\":[]}").RootElement));

        Assert.Empty((IReadOnlyList<string>)response["persistentUserIds"]);
        Assert.Empty((string[])response["deletedUserIds"]);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("{\"userIds\":\"abc\"}")]
    [InlineData("{\"userIds\":[1]}")]
    [InlineData("{\"userIds\":[\"\"]}")]
    public void Snapshot_RejectsBodiesWithoutIdentifierList(string json)
    {
        Assert.Throws<FormatException>(() => BaasSnapshot.ReadUserIds(JsonDocument.Parse(json).RootElement));
    }

    [Fact]
    public void Patch_AppliesMergePatchAndIgnoresServiceFields()
    {
        var user = BaasUser.CreateDevice("0123456789abcdef", ManualTimeProvider.Start);
        var merge = JsonDocument.Parse(
            "{\"nickname\":\"Консоль\",\"country\":\"RU\",\"birthday\":\"2001-02-03\",\"id\":\"hacker\",\"extras\":{\"self\":{\"nxAccount\":\"blob\"}},\"thumbnailUrl\":null}").RootElement;

        var patched = BaasUserPatch.Apply(user, merge, ManualTimeProvider.Start.AddMinutes(1));

        Assert.Equal("Консоль", patched.AttributeString("nickname", string.Empty));
        Assert.Equal("RU", patched.AttributeString("country", string.Empty));
        Assert.Equal("2001-02-03", patched.AttributeString("birthday", string.Empty));
        Assert.Equal("blob", patched.AttributeString("extras/self/nxAccount"));
        Assert.False(patched.Attributes.ContainsKey("thumbnailUrl"));
        Assert.False(patched.Attributes.ContainsKey("id"));
        Assert.Equal("0123456789abcdef", patched.Id);
        Assert.Equal(ManualTimeProvider.Start.AddMinutes(1), patched.UpdatedAt);
    }

    [Fact]
    public void Patch_AppliesJsonPatchOperations()
    {
        var user = BaasUser.CreateDevice("0123456789abcdef", ManualTimeProvider.Start)
            .WithAttributes(new Dictionary<string, JsonElement> { ["country"] = JsonSerializer.SerializeToElement("JP") }, ManualTimeProvider.Start);
        var operations = JsonDocument.Parse(
            "[{\"op\":\"replace\",\"path\":\"/nickname\",\"value\":\"Player\"},{\"op\":\"remove\",\"path\":\"/country\"},{\"op\":\"add\",\"path\":\"/permissions/friends\",\"value\":\"FRIENDS\"}]").RootElement;

        var patched = BaasUserPatch.Apply(user, operations, ManualTimeProvider.Start);

        Assert.Equal("Player", patched.AttributeString("nickname", string.Empty));
        Assert.Null(patched.AttributeString("country"));
        Assert.Equal("FRIENDS", patched.AttributeString("permissions/friends", "EVERYONE"));
    }

    [Theory]
    [InlineData("\"text\"")]
    [InlineData("[{\"op\":\"replace\",\"path\":\"/nickname\"}]")]
    [InlineData("[{\"op\":\"destroy\",\"path\":\"/nickname\",\"value\":\"x\"}]")]
    [InlineData("[{\"op\":\"replace\",\"path\":\"/../secret\",\"value\":\"x\"}]")]
    public void Patch_RejectsMalformedChanges(string json)
    {
        var user = BaasUser.CreateDevice("0123456789abcdef", ManualTimeProvider.Start);

        Assert.Throws<FormatException>(() => BaasUserPatch.Apply(user, JsonDocument.Parse(json).RootElement, ManualTimeProvider.Start));
    }

    [Fact]
    public void Document_ReturnsLinkedUserWithRunXExtras()
    {
        var accountId = new AccountId(0x1234_5678_9ABC_DEF0);
        var linked = BaasUser.CreateLinked("0123456789abcdef", accountId, "fedcba9876543210", "000012345678", ManualTimeProvider.Start)
            .WithAttributes(new Dictionary<string, JsonElement>
            {
                ["extras/self/playLog"] = JsonSerializer.SerializeToElement("[]"),
                ["permissions/friends"] = JsonSerializer.SerializeToElement("SELF"),
            }, ManualTimeProvider.Start);

        var document = BaasUserDocument.From(linked, "RunXPlayer");

        Assert.Equal("RunXPlayer", document["nickname"]);
        var links = (Dictionary<string, object>)document["links"];
        Assert.Equal("fedcba9876543210", ((Dictionary<string, object>)links["nintendoAccount"])["id"]);
        Assert.Equal("000012345678", ((Dictionary<string, object>)links["friendCode"])["id"]);
        Assert.Equal("SELF", ((Dictionary<string, object>)document["permissions"])["friends"]);
        var extras = (Dictionary<string, object>)document["extras"];
        Assert.Equal("[]", ((JsonElement)((Dictionary<string, object>)extras["self"])["playLog"]).GetString());
        Assert.Empty((Dictionary<string, object>)extras["friends"]);
        Assert.False((bool)document["deleted"]);
        Assert.Equal(ManualTimeProvider.Start.ToUnixTimeSeconds(), document["createdAt"]);
    }

    [Fact]
    public async Task PatchUserAsync_SavesAndReturnsUpdatedUser()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var created = await context.BaasUsers.CreateUserAsync(CancellationToken.None);

        var patched = await context.BaasUsers.PatchUserAsync(
            created.User.Id, JsonDocument.Parse("{\"nickname\":\"Player\"}").RootElement, CancellationToken.None);

        Assert.NotNull(patched);
        Assert.Equal("Player", (await context.BaasUsers.DocumentAsync(created.User.Id, CancellationToken.None))!["nickname"]);
        Assert.Null(await context.BaasUsers.PatchUserAsync("ffffffffffffffff", JsonDocument.Parse("{}").RootElement, CancellationToken.None));
    }

    [Fact]
    public async Task PushChannel_IsStoredAndEchoedInFull()
    {
        using var context = ConsoleAccountsTestContext.Create();
        const string userId = "0123456789abcdef";
        const string deviceId = "fedcba9876543210";

        var channel = await context.BaasUsers.SavePushChannelAsync(userId, deviceId, "npns", "token-1", CancellationToken.None);
        var document = channel.ToDocument();

        Assert.Equal(
            ["createdAt", "deviceAccountId", "deviceAttributes", "deviceToken", "service", "updatedAt", "userAttributes", "userId"],
            document.Keys);
        Assert.Equal("token-1", document["deviceToken"]);
        Assert.Equal(userId, document["userId"]);

        // Повторная регистрация обновляет токен и сохраняет время создания.
        var updated = await context.BaasUsers.SavePushChannelAsync(userId, deviceId, "npns", "token-2", CancellationToken.None);
        Assert.Equal(channel.CreatedAt, updated.CreatedAt);
        Assert.Equal("token-2", (await context.BaasUsers.FindPushChannelAsync(userId, deviceId, CancellationToken.None))!.DeviceToken);
        await context.BaasUsers.RemovePushChannelAsync(userId, deviceId, CancellationToken.None);
        Assert.Null(await context.BaasUsers.FindPushChannelAsync(userId, deviceId, CancellationToken.None));
    }

    [Fact]
    public async Task RemoveDeviceAccount_DetachesItFromUser()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var created = await context.BaasUsers.CreateUserAsync(CancellationToken.None);

        var updated = await context.BaasUsers.RemoveDeviceAccountAsync(created.User.Id, created.DeviceAccountId, CancellationToken.None);

        Assert.NotNull(updated);
        Assert.Empty(updated.DeviceAccountIds);
        Assert.Null(await context.BaasStore.FindDeviceAccountAsync(created.DeviceAccountId, CancellationToken.None));
        Assert.Null(await context.BaasUsers.RemoveDeviceAccountAsync(created.User.Id, "ffffffffffffffff", CancellationToken.None));
    }

    [Theory]
    [InlineData("not base64")]
    [InlineData("AAAA")]
    public void ImageUpload_RejectsNonJpegContent(string rawContent) =>
        Assert.Throws<FormatException>(() => BaasImageUpload.Validate(rawContent));

    [Fact]
    public void ImageUpload_AcceptsJpegAndAnswersWithStandardAvatar()
    {
        // Только начальный маркер JPEG: изображение не декодируется и не хранится.
        BaasImageUpload.Validate(Convert.ToBase64String([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10]));

        var response = BaasImageUpload.Response("0123456789abcdef", 1_900_000_000);

        Assert.Equal("STORED", response["state"]);
        Assert.Equal(ConsoleAvatar.SmallUrl, ((Dictionary<string, object>)response["content"])["url"]);
    }

    [Fact]
    public void FriendLists_AreEmptyInEnvelope()
    {
        var list = BaasFriendLists.Empty();

        Assert.Equal(0, list["count"]);
        Assert.Equal(string.Empty, list["etag"]);
        Assert.Empty((object[])list["items"]);
        Assert.Equal(100, list["itemsPerPage"]);
        var relationship = BaasFriendLists.Relationship("0123456789abcdef", "fedcba9876543210", null);
        Assert.Equal(false, relationship["isFriend"]);
        Assert.Empty((string[])relationship["sentFriendRequestIds"]);
    }
}
