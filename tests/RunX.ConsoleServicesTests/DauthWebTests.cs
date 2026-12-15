using System.Buffers.Text;
using System.Net;
using System.Text.Json;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Сквозные проверки dauth: запрос вызова (форма и JSON), токены устройства по одному и
/// по несколько за запрос, набор ключей с тем же идентификатором ключа и отказы 400
/// с ошибкой протокола на некорректные тела.
/// </summary>
public sealed class DauthWebTests
{
    private const string DauthHost = ConsoleServicesTestApp.DauthHost;
    private const string JsonContentType = "application/json; charset=utf-8";
    private const string InvalidParameterJson =
        "{\"errors\":[{\"code\":\"0014\",\"message\":\"Invalid parameter in request.\"}]}";

    [Theory]
    [InlineData("v5")]
    [InlineData("v6")]
    [InlineData("v7")]
    [InlineData("v8")]
    public async Task Challenge_FormVersions_ReturnsChallengeAndData(string version)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(
            ConsoleTestRequests.Form(HttpMethod.Post, $"/{version}/challenge", DauthHost, ("key_generation", "13")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonContentType, response.Content.Headers.ContentType?.ToString());
        Assert.True(response.Headers.CacheControl?.NoStore);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal(["challenge", "data"], json.EnumerateObject().Select(property => property.Name));
        var challenge = json.GetProperty("challenge").GetString()!;
        var data = json.GetProperty("data").GetString()!;

        // base64url без дополнения: 35 байт вызова и 16 байт данных.
        Assert.Equal(47, challenge.Length);
        Assert.Equal(22, data.Length);
        Assert.Equal(35, Base64Url.DecodeFromChars(challenge).Length);
        Assert.Equal(16, Base64Url.DecodeFromChars(data).Length);
    }

    [Fact]
    public async Task Challenge_V8Json_ReturnsNewValuesEveryTime()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var first = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, "/v8/challenge", "{\"key_generation\":21}", DauthHost));
        using var second = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, "/v8/challenge", "{\"key_generation\":21}", DauthHost));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var firstJson = await ConsoleTestRequests.ReadJsonAsync(first);
        var secondJson = await ConsoleTestRequests.ReadJsonAsync(second);
        Assert.NotEqual(firstJson.GetProperty("challenge").GetString(), secondJson.GetProperty("challenge").GetString());
        Assert.NotEqual(firstJson.GetProperty("data").GetString(), secondJson.GetProperty("data").GetString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("{}")]
    public async Task Challenge_InvalidJson_Returns400InvalidParameter(string body)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, "/v8/challenge", body, DauthHost));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(JsonContentType, response.Content.Headers.ContentType?.ToString());
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(InvalidParameterJson, await ConsoleTestRequests.BodyAsync(response));
    }

    [Fact]
    public async Task Challenge_MissingKeyGenerationInForm_Returns400()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Form(HttpMethod.Post, "/v5/challenge", DauthHost, ("other", "13")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(InvalidParameterJson, await ConsoleTestRequests.BodyAsync(response));
    }

    [Fact]
    public async Task Challenge_UnsupportedContentType_Returns400()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(HttpMethod.Post, "/v5/device_auth_token", "{\"client_id\":\"x\"}", DauthHost));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(InvalidParameterJson, await ConsoleTestRequests.BodyAsync(response));
    }

    [Fact]
    public async Task DeviceTokens_TwoRequests_ReturnTwoVerifiableTokens()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var challenge = await ConsoleTestFlow.RequestChallengeAsync(client);
        var body = "{\"system_version\":\"00150001\",\"fw_revision\":\"0000\",\"ist\":true,\"key_generation\":16,\"challenge\":\"" + challenge
            + "\",\"mac\":\"AAAA\",\"token_requests\":[{\"client_id\":\"" + ConsoleTestFlow.ClientId + "\"},{\"client_id\":\""
            + ConsoleTestFlow.SecondClientId + "\"}]}";

        using var response = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, "/v8/device_auth_tokens", body, DauthHost));
        var jwks = await ConsoleTestFlow.GetKeysAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonContentType, response.Content.Headers.ContentType?.ToString());
        Assert.True(response.Headers.CacheControl?.NoStore);
        var results = (await ConsoleTestRequests.ReadJsonAsync(response)).GetProperty("results");
        Assert.Equal(2, results.GetArrayLength());

        var first = results[0];
        Assert.Equal(["client_id", "device_auth_token", "expires_in"], first.EnumerateObject().Select(property => property.Name));
        Assert.Equal(ConsoleTestFlow.ClientId, first.GetProperty("client_id").GetString());
        Assert.Equal(86400, first.GetProperty("expires_in").GetInt64());
        var token = first.GetProperty("device_auth_token").GetString()!;
        ConsoleJwt.VerifySignature(token, jwks);
        var payload = ConsoleJwt.Payload(token);
        Assert.Equal(ConsoleTestFlow.ClientId, payload.GetProperty("aud").GetString());
        Assert.Equal(DauthTokenService.Issuer, payload.GetProperty("iss").GetString());
        Assert.Equal(ConsoleIdentity.Subject, payload.GetProperty("sub").GetString());
        Assert.True(payload.GetProperty("nintendo").GetProperty("ist").GetBoolean());

        var secondToken = results[1].GetProperty("device_auth_token").GetString()!;
        Assert.Equal(ConsoleTestFlow.SecondClientId, results[1].GetProperty("client_id").GetString());
        ConsoleJwt.VerifySignature(secondToken, jwks);
        Assert.Equal(ConsoleTestFlow.SecondClientId, ConsoleJwt.Payload(secondToken).GetProperty("aud").GetString());
    }

    [Theory]
    [InlineData("v5")]
    [InlineData("v6")]
    [InlineData("v7")]
    public async Task DeviceToken_FormVersions_ReturnSingleVerifiableToken(string version)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var challenge = await ConsoleTestFlow.RequestChallengeAsync(client, version);

        using var response = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, $"/{version}/device_auth_token", DauthHost,
            ("challenge", challenge), ("client_id", ConsoleTestFlow.ClientId), ("ist", "false"), ("key_generation", "13"), ("system_version", "x"), ("mac", "AAAA")));
        var jwks = await ConsoleTestFlow.GetKeysAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal(["expires_in", "device_auth_token"], json.EnumerateObject().Select(property => property.Name));
        Assert.Equal(86400, json.GetProperty("expires_in").GetInt64());
        var token = json.GetProperty("device_auth_token").GetString()!;
        ConsoleJwt.VerifySignature(token, jwks);
        Assert.Equal(ConsoleTestFlow.ClientId, ConsoleJwt.Payload(token).GetProperty("aud").GetString());
    }

    [Fact]
    public async Task Keys_ReturnsJwksWithKidOfIssuedTokens()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var challenge = await ConsoleTestFlow.RequestChallengeAsync(client);
        var token = await RequestSingleTokenAsync(client, "v7", challenge);

        var jwks = await ConsoleTestFlow.GetKeysAsync(client, ConsoleServicesTestApp.AcertHost);

        var key = Assert.Single(jwks.GetProperty("keys").EnumerateArray());
        Assert.Equal(["kty", "alg", "kid", "use", "n", "e"], key.EnumerateObject().Select(property => property.Name));
        Assert.Equal("RSA", key.GetProperty("kty").GetString());
        Assert.Equal("RS256", key.GetProperty("alg").GetString());
        Assert.Equal("sig", key.GetProperty("use").GetString());
        Assert.Equal("AQAB", key.GetProperty("e").GetString());
        Assert.Equal(342, key.GetProperty("n").GetString()!.Length);
        Assert.Equal(ConsoleJwt.Header(token).GetProperty("kid").GetString(), key.GetProperty("kid").GetString());
    }

    [Fact]
    public async Task DeviceTokens_UnknownChallenge_Returns400ChallengeExpired()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var body = "{\"challenge\":\"" + Base64Url.EncodeToString(new byte[35]) + "\",\"token_requests\":[{\"client_id\":\"" + ConsoleTestFlow.ClientId + "\"}]}";

        using var response = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, "/v8/device_auth_tokens", body, DauthHost));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "{\"errors\":[{\"code\":\"0015\",\"message\":\"The challenge has expired.\"}]}",
            await ConsoleTestRequests.BodyAsync(response));
    }

    [Theory]
    [InlineData("{0}")]
    [InlineData("{\"token_requests\":[{\"client_id\":\"0123456789abcdef\"}]}")]
    [InlineData("{\"challenge\":\"{0}\"}")]
    [InlineData("{\"challenge\":\"{0}\",\"token_requests\":[]}")]
    [InlineData("{\"challenge\":\"{0}\",\"token_requests\":\"0123456789abcdef\"}")]
    [InlineData("{\"challenge\":\"{0}\",\"token_requests\":[{\"vendor_id\":\"akamai\"}]}")]
    [InlineData("{\"challenge\":\"{0}\",\"token_requests\":[{\"client_id\":\"\"}]}")]
    [InlineData("{\"challenge\":\"{0}\",\"token_requests\":[{\"client_id\":123}]}")]
    [InlineData("{\"challenge\":\"{0}\",\"token_requests\":[[\"0123456789abcdef\"]]}")]
    public async Task DeviceTokens_InvalidBody_Returns400InvalidParameter(string template)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var challenge = await ConsoleTestFlow.RequestChallengeAsync(client);

        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(HttpMethod.Post, "/v8/device_auth_tokens", template.Replace("{0}", challenge, StringComparison.Ordinal), DauthHost));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(InvalidParameterJson, await ConsoleTestRequests.BodyAsync(response));
    }

    [Fact]
    public async Task DeviceTokens_TooManyRequests_Returns400()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var challenge = await ConsoleTestFlow.RequestChallengeAsync(client);
        var requests = string.Join(",", Enumerable.Repeat("{\"client_id\":\"" + ConsoleTestFlow.ClientId + "\"}", 33));
        var body = "{\"challenge\":\"" + challenge + "\",\"token_requests\":[" + requests + "]}";

        using var response = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, "/v8/device_auth_tokens", body, DauthHost));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(InvalidParameterJson, await ConsoleTestRequests.BodyAsync(response));
    }

    [Fact]
    public async Task DeviceToken_FormWithoutClientId_Returns400()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var challenge = await ConsoleTestFlow.RequestChallengeAsync(client, "v7");

        using var response = await client.SendAsync(
            ConsoleTestRequests.Form(HttpMethod.Post, "/v7/device_auth_token", DauthHost, ("challenge", challenge), ("client_id", " ")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(InvalidParameterJson, await ConsoleTestRequests.BodyAsync(response));
    }

    [Fact]
    public async Task Challenge_BodyOverLimit_IsRejectedWithoutReading()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var body = "{\"key_generation\":\"" + new string('a', 70_000) + "\"}";

        using var response = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, "/v8/challenge", body, DauthHost));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    private static async Task<string> RequestSingleTokenAsync(HttpClient client, string version, string challenge)
    {
        using var response = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, $"/{version}/device_auth_token", DauthHost, ("challenge", challenge), ("client_id", ConsoleTestFlow.ClientId)));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = (await ConsoleTestRequests.ReadJsonAsync(response)).GetProperty("device_auth_token").GetString();
        return token ?? throw new InvalidOperationException("В ответе нет токена.");
    }
}
