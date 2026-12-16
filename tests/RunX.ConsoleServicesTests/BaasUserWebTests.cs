using System.Net;
using System.Text.Json;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Сквозные проверки BaaS с пользователем: чтение и изменение пользователя, привязка
/// к аккаунту RunX, канал уведомлений, пустые списки друзей, загрузка изображения
/// и стандартный аватар.
/// </summary>
public sealed class BaasUserWebTests
{
    private const string BaasHost = ConsoleServicesTestApp.BaasHost;
    private const string JsonContentType = "application/json; charset=utf-8";

    [Fact]
    public async Task GetUser_ReturnsUserWithoutPassword()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var userId = (await ConsoleTestFlow.CreateBaasUserAsync(client)).GetProperty("id").GetString()!;

        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/1.0.0/users/" + userId, BaasHost));
        using var missing = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/1.0.0/users/ffffffffffffffff", BaasHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonContentType, response.Content.Headers.ContentType?.ToString());
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal(userId, json.GetProperty("id").GetString());
        Assert.False(json.GetProperty("deviceAccounts")[0].TryGetProperty("password", out _));

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("resource_is_not_found", (await ConsoleTestRequests.ReadJsonAsync(missing)).GetProperty("errorCode").GetString());
    }

    [Theory]
    [InlineData("application/json")]
    [InlineData("application/json-patch+json")]
    [InlineData("application/merge-patch+json")]
    public async Task PatchUser_StoresFieldsAndReturnsFullUser(string contentType)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var userId = (await ConsoleTestFlow.CreateBaasUserAsync(client)).GetProperty("id").GetString()!;

        using var response = await client.SendAsync(ConsoleTestRequests.Json(
            HttpMethod.Patch, "/1.0.0/users/" + userId,
            "{\"nickname\":\"ConsoleUser\",\"country\":\"RU\",\"birthday\":\"2001-02-03\",\"extras\":{\"self\":{\"nxAccount\":\"01606150AAAAAAAA\"}}}",
            BaasHost).WithContentType(contentType));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal("ConsoleUser", json.GetProperty("nickname").GetString());
        Assert.Equal("RU", json.GetProperty("country").GetString());
        Assert.Equal("2001-02-03", json.GetProperty("birthday").GetString());
        Assert.Equal("01606150AAAAAAAA", json.GetProperty("extras").GetProperty("self").GetProperty("nxAccount").GetString());

        using var stored = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/1.0.0/users/" + userId, BaasHost));
        Assert.Equal("ConsoleUser", (await ConsoleTestRequests.ReadJsonAsync(stored)).GetProperty("nickname").GetString());
    }

    [Fact]
    public async Task PatchUser_AcceptsJsonPatchList()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var userId = (await ConsoleTestFlow.CreateBaasUserAsync(client)).GetProperty("id").GetString()!;

        using var response = await client.SendAsync(ConsoleTestRequests.Json(
            HttpMethod.Patch, "/1.0.0/users/" + userId,
            "[{\"op\":\"replace\",\"path\":\"/nickname\",\"value\":\"Patched\"}]", BaasHost).WithContentType("application/json-patch+json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Patched", (await ConsoleTestRequests.ReadJsonAsync(response)).GetProperty("nickname").GetString());
    }

    [Fact]
    public async Task PatchUser_WithWrongContentTypeOrBody_IsRejected()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var userId = (await ConsoleTestFlow.CreateBaasUserAsync(client)).GetProperty("id").GetString()!;

        using var text = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Patch, "/1.0.0/users/" + userId, "{\"nickname\":\"x\"}", BaasHost)
            .WithContentType("text/plain"));
        using var broken = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Patch, "/1.0.0/users/" + userId, "\"just a string\"", BaasHost));
        using var missing = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Patch, "/1.0.0/users/ffffffffffffffff", "{}", BaasHost));

        Assert.Equal(HttpStatusCode.BadRequest, text.StatusCode);
        Assert.Equal("invalid_params", (await ConsoleTestRequests.ReadJsonAsync(text)).GetProperty("errorCode").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, broken.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task PushChannel_ReturnsFullEchoObject()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var created = await ConsoleTestFlow.CreateBaasUserAsync(client);
        var userId = created.GetProperty("id").GetString()!;
        var deviceId = created.GetProperty("deviceAccounts")[0].GetProperty("id").GetString()!;
        var path = $"/1.0.0/push_channels/{userId}/{deviceId}";

        using var put = await client.SendAsync(ConsoleTestRequests.Json(
            HttpMethod.Put, path, "{\"service\":\"npns\",\"deviceToken\":\"push-token-123\"}", BaasHost));
        using var get = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, path, BaasHost));
        using var delete = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Delete, path, BaasHost));
        using var gone = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, path, BaasHost));

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(put);
        Assert.Equal(
            ["createdAt", "deviceAccountId", "deviceAttributes", "deviceToken", "service", "updatedAt", "userAttributes", "userId"],
            json.EnumerateObject().Select(property => property.Name));
        Assert.Equal("npns", json.GetProperty("service").GetString());
        Assert.Equal("push-token-123", json.GetProperty("deviceToken").GetString());
        Assert.Equal(userId, json.GetProperty("userId").GetString());
        Assert.Equal(deviceId, json.GetProperty("deviceAccountId").GetString());
        Assert.Equal("push-token-123", (await ConsoleTestRequests.ReadJsonAsync(get)).GetProperty("deviceToken").GetString());
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task PushChannel_WithoutRequiredFields_Returns400()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Json(
            HttpMethod.Put, "/1.0.0/push_channels/0123456789abcdef/fedcba9876543210", "{\"service\":\"npns\"}", BaasHost));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task FriendLists_AreEmptyOnBothVersions()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var userId = (await ConsoleTestFlow.CreateBaasUserAsync(client)).GetProperty("id").GetString()!;
        var paths = new[]
        {
            $"/2.0.0/users/{userId}/friends", $"/1.0.0/users/{userId}/friends", $"/2.0.0/users/{userId}/friend_requests",
            $"/2.0.0/users/{userId}/friend_requests/inbox", $"/1.0.0/users/{userId}/friend_requests/outbox",
            $"/2.0.0/users/{userId}/relationships", $"/1.0.0/users/{userId}/blocks",
        };

        foreach (var path in paths)
        {
            using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, path, BaasHost));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("{\"count\":0,\"etag\":\"\",\"items\":[],\"itemsPerPage\":100}", await ConsoleTestRequests.BodyAsync(response));
        }

        using var relationship = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, $"/2.0.0/users/{userId}/relationships/{userId}", BaasHost));
        Assert.Equal(HttpStatusCode.OK, relationship.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(relationship);
        Assert.Equal(userId, json.GetProperty("userId").GetString());
        Assert.Equal(userId, json.GetProperty("targetUserId").GetString());
        Assert.False(json.GetProperty("isFriend").GetBoolean());
        Assert.Equal(userId, json.GetProperty("targetUser").GetProperty("id").GetString());
    }

    [Fact]
    public async Task Federation_LinksDeviceAccountToRunXAccount()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var browser = app.CreateBrowserClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var tokens = await ConsoleTestFlow.ExchangeCodeAsync(
            client, await ConsoleTestFlow.SignInOnPageAsync(browser, "RunXPlayer", ConsoleTestFlow.Password));
        var idToken = tokens.GetProperty("id_token").GetString()!;
        var created = await ConsoleTestFlow.CreateBaasUserAsync(client);
        var device = created.GetProperty("deviceAccounts")[0];

        using var response = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/1.0.0/federation", BaasHost,
            ("id", device.GetProperty("id").GetString()!),
            ("password", device.GetProperty("password").GetString()!),
            ("idp", "nintendoAccount"),
            ("idToken", idToken)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ConsoleTestRequests.ReadJsonAsync(response);
        var user = body.GetProperty("user");
        Assert.Equal("RunXPlayer", user.GetProperty("nickname").GetString());
        var links = user.GetProperty("links");
        Assert.Equal(ConsoleJwt.Payload(idToken).GetProperty("sub").GetString(), links.GetProperty("nintendoAccount").GetProperty("id").GetString());
        Assert.Matches("^[0-9]{12}$", links.GetProperty("friendCode").GetProperty("id").GetString()!);
        Assert.Equal(user.GetProperty("id").GetString(), ConsoleJwt.Payload(body.GetProperty("accessToken").GetString()!).GetProperty("sub").GetString());
        Assert.Equal("RunXPlayer", user.GetProperty("nickname").GetString());

        // После привязки вход по аккаунту устройства возвращает того же пользователя с ником RunX.
        using var login = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/1.0.0/login", BaasHost,
            ("id", device.GetProperty("id").GetString()!), ("password", device.GetProperty("password").GetString()!)));
        var loggedIn = (await ConsoleTestRequests.ReadJsonAsync(login)).GetProperty("user");
        Assert.Equal(user.GetProperty("id").GetString(), loggedIn.GetProperty("id").GetString());
        Assert.Equal("RunXPlayer", loggedIn.GetProperty("nickname").GetString());
    }

    [Fact]
    public async Task Federation_WithForeignIdToken_Returns400()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var device = (await ConsoleTestFlow.CreateBaasUserAsync(client)).GetProperty("deviceAccounts")[0];

        using var response = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/1.0.0/federation", BaasHost,
            ("id", device.GetProperty("id").GetString()!),
            ("password", device.GetProperty("password").GetString()!),
            ("idp", "nintendoAccount"),
            ("idToken", "header.payload.signature")));
        using var wrongProvider = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/1.0.0/federation", BaasHost,
            ("id", device.GetProperty("id").GetString()!),
            ("password", device.GetProperty("password").GetString()!),
            ("idp", "google"),
            ("idToken", "header.payload.signature")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_idp_account", (await ConsoleTestRequests.ReadJsonAsync(response)).GetProperty("errorCode").GetString());
        Assert.Equal("invalid_idp", (await ConsoleTestRequests.ReadJsonAsync(wrongProvider)).GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task ImageUpload_Answers201AndRejectsNonJpeg()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var ownerId = (await ConsoleTestFlow.CreateBaasUserAsync(client)).GetProperty("id").GetString()!;
        var jpeg = Convert.ToBase64String([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x00]);

        using var response = await client.SendAsync(ConsoleTestRequests.Json(
            HttpMethod.Post, "/1.0.0/image_upload",
            "{\"rawContent\":\"" + jpeg + "\",\"ownerId\":\"" + ownerId + "\",\"allowTransform\":false}", BaasHost));
        using var broken = await client.SendAsync(ConsoleTestRequests.Json(
            HttpMethod.Post, "/1.0.0/image_upload", "{\"rawContent\":\"AAAA\",\"ownerId\":\"" + ownerId + "\"}", BaasHost));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal("STORED", json.GetProperty("state").GetString());
        Assert.Equal(ownerId, json.GetProperty("ownerId").GetString());
        Assert.Equal(ConsoleAvatar.SmallUrl, json.GetProperty("content").GetProperty("url").GetString());
        Assert.Equal(2147483647, json.GetProperty("content").GetProperty("urlExpiresAt").GetInt64());
        Assert.Equal(HttpStatusCode.BadRequest, broken.StatusCode);
        Assert.Equal("invalid_params", (await ConsoleTestRequests.ReadJsonAsync(broken)).GetProperty("errorCode").GetString());
    }

    [Theory]
    [InlineData("/1/default")]
    [InlineData("/1/fr_0123456789abcdef")]
    [InlineData("/2/default?width=512&height=512")]
    public async Task Avatar_IsServedAsJpegFromImageServerOnly(string path)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, path, ConsoleServicesTestApp.CdnImageHost));
        using var other = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, path, BaasHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.ToString());
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 256);
        Assert.Equal((byte)0xFF, bytes[0]);
        Assert.Equal((byte)0xD8, bytes[1]);

        // Путь общий: на другом имени он не отвечает.
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
    }
}
