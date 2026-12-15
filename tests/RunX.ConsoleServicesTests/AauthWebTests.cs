using System.Net;
using System.Text.Json;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Сквозные проверки aauth: токен приложения на всех версиях маршрута с политикой
/// <c>FREE</c> и пустыми настройками, время сервера двумя строками и в заголовках,
/// отказ 400 с кодом aauth на некорректную форму.
/// </summary>
public sealed class AauthWebTests
{
    private const string InvalidParameterJson =
        "{\"errors\":[{\"code\":\"0118\",\"message\":\"Invalid parameter in request.\"}]}";

    [Theory]
    [InlineData("/v1/application_auth_token")]
    [InlineData("/v2-44cd4221f90742b5f37a4948b37dacf024d0bb14dde86db0af20ec300a36a0fe/application_auth_token")]
    [InlineData("/v3/application_auth_token")]
    [InlineData("/v4/application_auth_token")]
    [InlineData("/v5/application_auth_token")]
    public async Task ApplicationToken_AllVersions_ReturnTokenWithFreePlay(string path)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, path, ConsoleServicesTestApp.AauthHost,
            ("application_id", ConsoleTestFlow.ApplicationId),
            ("application_version", ConsoleTestFlow.ApplicationVersion),
            ("device_auth_token", "header.payload.signature"),
            ("auth_type", "DIGITAL"),
            ("cert", "AAAA")));
        var jwks = await ConsoleTestFlow.GetKeysAsync(client, ConsoleServicesTestApp.AcertHost);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json; charset=utf-8", response.Content.Headers.ContentType?.ToString());
        Assert.True(response.Headers.CacheControl?.NoStore);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal(
            ["expires_in", "application_auth_token", "settings", "online_play_policy"],
            json.EnumerateObject().Select(property => property.Name));
        Assert.Equal(86400, json.GetProperty("expires_in").GetInt64());
        Assert.Equal(JsonValueKind.Array, json.GetProperty("settings").ValueKind);
        Assert.Equal(0, json.GetProperty("settings").GetArrayLength());
        Assert.Equal("FREE", json.GetProperty("online_play_policy").GetString());

        var token = json.GetProperty("application_auth_token").GetString()!;
        ConsoleJwt.VerifySignature(token, jwks);
        Assert.Equal(AauthTokenService.KeysUrl, ConsoleJwt.Header(token).GetProperty("jku").GetString());
        var payload = ConsoleJwt.Payload(token);
        Assert.Equal(ConsoleTestFlow.ApplicationId, payload.GetProperty("sub").GetString());
        Assert.Equal(AauthTokenService.Issuer, payload.GetProperty("iss").GetString());
        var nintendo = payload.GetProperty("nintendo");
        Assert.Equal(ConsoleTestFlow.ApplicationId, nintendo.GetProperty("ai").GetString());
        Assert.Equal(ConsoleTestFlow.ApplicationVersion, nintendo.GetProperty("av").GetString());
        Assert.Equal("FREE", nintendo.GetProperty("opp").GetString());
    }

    [Fact]
    public async Task ApplicationToken_NewerHostAndMediaType_ReturnToken()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/v5/application_auth_token", ConsoleServicesTestApp.AauthHacHost,
            ("application_id", ConsoleTestFlow.ApplicationId),
            ("application_version", ConsoleTestFlow.ApplicationVersion),
            ("device_auth_token", "header.payload.signature"),
            ("media_type", "SYSTEM")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal("FREE", json.GetProperty("online_play_policy").GetString());
    }

    [Theory]
    [InlineData("application_id")]
    [InlineData("application_version")]
    public async Task ApplicationToken_MissingRequiredField_Returns400(string missing)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var fields = new List<(string Key, string Value)>
        {
            ("application_id", ConsoleTestFlow.ApplicationId),
            ("application_version", ConsoleTestFlow.ApplicationVersion),
            ("device_auth_token", "header.payload.signature"),
        };
        fields.RemoveAll(field => field.Key == missing);

        using var response = await client.SendAsync(
            ConsoleTestRequests.Form(HttpMethod.Post, "/v5/application_auth_token", ConsoleServicesTestApp.AauthHost, [.. fields]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(InvalidParameterJson, await ConsoleTestRequests.BodyAsync(response));
    }

    [Fact]
    public async Task ApplicationToken_WithoutDeviceTokenAndCertificate_ReturnsToken()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        // Токен устройства и сертификат не проверяются: RunX не проверяет лицензию на игру.
        using var response = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/v5/application_auth_token", ConsoleServicesTestApp.AauthHost,
            ("application_id", ConsoleTestFlow.ApplicationId), ("application_version", ConsoleTestFlow.ApplicationVersion)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal("FREE", json.GetProperty("online_play_policy").GetString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("{\"application_id\":\"x\"}")]
    public async Task ApplicationToken_EmptyOrJsonBody_Returns400(string body)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v5/application_auth_token")
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
        };

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(InvalidParameterJson, await ConsoleTestRequests.BodyAsync(response));
    }

    [Fact]
    public async Task Time_ReturnsTwoLinesAndHeaders()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/v1/time", ConsoleServicesTestApp.AauthHost));

        var after = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain; charset=utf-8", response.Content.Headers.ContentType?.ToString());
        Assert.True(response.Headers.CacheControl?.NoStore);
        var lines = await ConsoleTestRequests.LinesAsync(response);
        Assert.Equal(2, lines.Length);
        var unixTime = Assert.IsType<long>(long.Parse(lines[0], System.Globalization.CultureInfo.InvariantCulture));
        Assert.InRange(unixTime, before, after);
        Assert.Equal("127.0.0.1", lines[1]);
        Assert.Equal(lines[0], Assert.Single(response.Headers.GetValues("X-NINTENDO-UNIXTIME")));
        Assert.Equal(lines[1], Assert.Single(response.Headers.GetValues("X-NINTENDO-GLOBAL-IP")));
    }
}
