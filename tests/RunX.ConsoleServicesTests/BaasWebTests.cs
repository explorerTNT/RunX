using System.Net;
using System.Text.Json;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Сквозные проверки BaaS без пользователя: анонимный токен с идентификатором издателя
/// и адресом набора ключей, наборы ключей на обоих путях и только на имени BaaS, снимок
/// пользователей, создание пользователя с аккаунтом устройства, вход по выданному
/// аккаунту и отказ чужому аккаунту устройства.
/// </summary>
public sealed class BaasWebTests
{
    private const string BaasHost = ConsoleServicesTestApp.BaasHost;
    private const string JsonContentType = "application/json; charset=utf-8";

    [Theory]
    [InlineData(ConsoleServicesTestApp.BaasHost)]
    [InlineData(ConsoleServicesTestApp.BaasFriendsHost)]
    public async Task ApplicationToken_ReturnsAnonymousTokenOfBaasIssuer(string host)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var jwks = await ConsoleTestFlow.GetCertificatesAsync(client, "/1.0.0/certificates", host);

        using var response = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/1.0.0/application/token", host,
            ("grantType", "public_client"), ("assertion", "header.payload.signature"), ("penneId", "x")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonContentType, response.Content.Headers.ContentType?.ToString());
        Assert.True(response.Headers.CacheControl?.NoStore);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal(["accessToken", "tokenType", "expiresIn"], json.EnumerateObject().Select(property => property.Name));
        Assert.Equal("Bearer", json.GetProperty("tokenType").GetString());
        Assert.Equal(10800, json.GetProperty("expiresIn").GetInt64());

        // Подпись проверяется ключом из набора с тем же идентификатором, что у издателя BaaS.
        var token = json.GetProperty("accessToken").GetString()!;
        ConsoleJwt.VerifySignature(token, jwks);
        var header = ConsoleJwt.Header(token);
        Assert.Equal("https://m-lp1.baas.nintendo.com/1.0.0/certificates", header.GetProperty("jku").GetString());
        var payload = ConsoleJwt.Payload(token);
        Assert.Equal("token", payload.GetProperty("typ").GetString());
        Assert.Equal(1, payload.GetProperty("bs:grt").GetInt32());
        Assert.Equal(BaasTokenService.Issuer, payload.GetProperty("iss").GetString());
        Assert.Equal(BaasTokenService.ClientId, payload.GetProperty("aud").GetString());
    }

    [Fact]
    public async Task Certificates_AreServedOnBothPathsAndOnlyForBaasHosts()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        var certificates = await ConsoleTestFlow.GetCertificatesAsync(client, "/1.0.0/certificates", BaasHost);
        var internalCertificates = await ConsoleTestFlow.GetCertificatesAsync(client, "/1.0.0/internal_certificates", BaasHost);
        var friendsHost = await ConsoleTestFlow.GetCertificatesAsync(client, "/1.0.0/certificates", ConsoleServicesTestApp.BaasFriendsHost);
        var accounts = await ConsoleTestFlow.GetCertificatesAsync(client, "/1.0.0/certificates", ConsoleServicesTestApp.AccountsHost);
        var dauth = await ConsoleTestFlow.GetKeysAsync(client);

        var baasKid = Assert.Single(certificates.GetProperty("keys").EnumerateArray()).GetProperty("kid").GetString();
        Assert.Equal(baasKid, Assert.Single(internalCertificates.GetProperty("keys").EnumerateArray()).GetProperty("kid").GetString());
        Assert.Equal(baasKid, Assert.Single(friendsHost.GetProperty("keys").EnumerateArray()).GetProperty("kid").GetString());

        // Один ключ под тремя идентификаторами: dauth, BaaS и Accounts.
        var accountsKid = Assert.Single(accounts.GetProperty("keys").EnumerateArray()).GetProperty("kid").GetString();
        var signingKid = Assert.Single(dauth.GetProperty("keys").EnumerateArray()).GetProperty("kid").GetString();
        Assert.NotEqual(baasKid, accountsKid);
        Assert.NotEqual(baasKid, signingKid);
        Assert.NotEqual(accountsKid, signingKid);
        var modulus = Assert.Single(dauth.GetProperty("keys").EnumerateArray()).GetProperty("n").GetString();
        Assert.Equal(modulus, Assert.Single(certificates.GetProperty("keys").EnumerateArray()).GetProperty("n").GetString());
        Assert.Equal(modulus, Assert.Single(accounts.GetProperty("keys").EnumerateArray()).GetProperty("n").GetString());

        // На остальных именах путь сертификатов не отвечает: у них другой издатель или его нет.
        using var dauthCertificates = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/1.0.0/certificates", ConsoleServicesTestApp.DauthHost));
        Assert.Equal(HttpStatusCode.NotFound, dauthCertificates.StatusCode);
        using var noHost = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/1.0.0/certificates"));
        Assert.Equal(HttpStatusCode.NotFound, noHost.StatusCode);
    }

    [Fact]
    public async Task ApplicationToken_WithoutAssertion_Returns400InBaasErrorFormat()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Form(HttpMethod.Post, "/1.0.0/application/token", BaasHost, ("grantType", "public_client")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal(["type", "title", "status", "errorCode", "detail", "instance"], json.EnumerateObject().Select(property => property.Name));
        Assert.Equal("invalid_params", json.GetProperty("errorCode").GetString());
        Assert.Equal(400, json.GetProperty("status").GetInt32());
        Assert.Equal("https://baas.nintendo.com/errors/1.0.0/400/invalid_params", json.GetProperty("type").GetString());
        Assert.Equal("/1.0.0/application/token", json.GetProperty("instance").GetString());
    }

    [Fact]
    public async Task Snapshot_ReturnsSameIdentifiersAndNobodyDeleted()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Json(
            HttpMethod.Post, "/1.0.0/devices/snapshot", "{\"userIds\":[\"0123456789abcdef\",\"ffffffffffffffff\"]}", BaasHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "{\"deletedUserIds\":[],\"persistentUserIds\":[\"0123456789abcdef\",\"ffffffffffffffff\"]}",
            await ConsoleTestRequests.BodyAsync(response));
    }

    [Theory]
    [InlineData("{\"userIds\":[]}")]
    [InlineData("{\"other\":[]}")]
    [InlineData("not json")]
    public async Task Snapshot_HandlesEmptyAndMalformedBodies(string body)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, "/1.0.0/devices/snapshot", body, BaasHost));

        Assert.Equal(body == "{\"userIds\":[]}" ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateUser_Returns201WithDeviceAccountAndPassword()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        var json = await ConsoleTestFlow.CreateBaasUserAsync(client);

        Assert.Matches("^[0-9a-f]{16}$", json.GetProperty("id").GetString()!);
        var device = json.GetProperty("deviceAccounts")[0];
        Assert.Matches("^[0-9a-f]{16}$", device.GetProperty("id").GetString()!);
        Assert.Matches("^[A-Za-z0-9]{40}$", device.GetProperty("password").GetString()!);
        Assert.Equal(string.Empty, json.GetProperty("nickname").GetString());
        Assert.Equal("0000-00-00", json.GetProperty("birthday").GetString());
        Assert.Equal(["self", "favoriteFriends", "friends", "foaf", "everyone"], json.GetProperty("extras").EnumerateObject().Select(property => property.Name));
        Assert.False(json.TryGetProperty("presence", out _));
        Assert.False(json.TryGetProperty("summary", out _));
    }

    [Fact]
    public async Task CreateUser_SetsLocationHeader()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var request = ConsoleTestRequests.Empty(HttpMethod.Post, "/1.0.0/users", BaasHost)
            .WithHeader("Authorization", "Bearer " + await ConsoleTestFlow.RequestBaasTokenAsync(client));

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal("/1.0.0/users/" + json.GetProperty("id").GetString(), response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Login_ReturnsTokensAndUser_WithoutPresenceAndSummary()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var jwks = await ConsoleTestFlow.GetCertificatesAsync(client, "/1.0.0/certificates", BaasHost);
        var created = await ConsoleTestFlow.CreateBaasUserAsync(client);
        var device = created.GetProperty("deviceAccounts")[0];

        using var response = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/1.0.0/login", BaasHost, ("id", device.GetProperty("id").GetString()!), ("password", device.GetProperty("password").GetString()!)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal(["expiresIn", "user", "idToken", "accessToken", "tokenType"], json.EnumerateObject().Select(property => property.Name));
        Assert.Equal(10800, json.GetProperty("expiresIn").GetInt64());
        Assert.Equal("Bearer", json.GetProperty("tokenType").GetString());
        var user = json.GetProperty("user");
        Assert.Equal(created.GetProperty("id").GetString(), user.GetProperty("id").GetString());
        Assert.Equal(device.GetProperty("id").GetString(), user.GetProperty("deviceAccounts")[0].GetProperty("id").GetString());
        Assert.False(user.GetProperty("deviceAccounts")[0].TryGetProperty("password", out _));
        Assert.False(user.TryGetProperty("presence", out _));
        Assert.False(user.TryGetProperty("summary", out _));

        var accessToken = json.GetProperty("accessToken").GetString()!;
        var idToken = json.GetProperty("idToken").GetString()!;
        ConsoleJwt.VerifySignature(accessToken, jwks);
        ConsoleJwt.VerifySignature(idToken, jwks);
        Assert.Equal(2, ConsoleJwt.Payload(accessToken).GetProperty("bs:grt").GetInt32());
        Assert.Equal(device.GetProperty("id").GetString(), ConsoleJwt.Payload(accessToken).GetProperty("bs:did").GetString());
        Assert.Equal("id_token", ConsoleJwt.Payload(idToken).GetProperty("typ").GetString());
        Assert.Equal(user.GetProperty("id").GetString(), ConsoleJwt.Payload(idToken).GetProperty("sub").GetString());
    }

    [Fact]
    public async Task Login_UnknownDeviceAccount_IsAdoptedThenWrongPasswordIsRejected()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var adopted = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/1.0.0/login", BaasHost, ("id", "0123456789abcdef"), ("password", "foreign-device-password")));
        using var response = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/1.0.0/login", BaasHost, ("id", "0123456789abcdef"), ("password", "another-device-password")));

        Assert.Equal(HttpStatusCode.OK, adopted.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal("invalid_device_account", json.GetProperty("errorCode").GetString());
        Assert.Equal(400, json.GetProperty("status").GetInt32());
        Assert.Equal("/1.0.0/login", json.GetProperty("instance").GetString());
        // Значение из запроса не попадает в тело ошибки.
        Assert.DoesNotContain("foreign-device-password", json.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_WrongPassword_Returns400InvalidDeviceAccount()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var created = await ConsoleTestFlow.CreateBaasUserAsync(client);

        using var response = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/1.0.0/login", BaasHost,
            ("id", created.GetProperty("deviceAccounts")[0].GetProperty("id").GetString()!), ("password", "wrong-password-000000")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_device_account", (await ConsoleTestRequests.ReadJsonAsync(response)).GetProperty("errorCode").GetString());
    }
}
