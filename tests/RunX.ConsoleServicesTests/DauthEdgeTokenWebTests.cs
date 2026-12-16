using System.Net;
using System.Text.Json;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Edge-токены dauth: запрос версии v8 в JSON возвращает по токену на каждую пару
/// клиент-поставщик, запросы v5-v7 в форме возвращают один токен. Токен требуется
/// только вместе с действительным вызовом.
/// </summary>
public sealed class DauthEdgeTokenWebTests
{
    private const string DauthHost = ConsoleServicesTestApp.DauthHost;
    private const string InvalidParameterJson =
        "{\"errors\":[{\"code\":\"0014\",\"message\":\"Invalid parameter in request.\"}]}";

    [Theory]
    [InlineData("/v8/edge_tokens")]
    [InlineData("/v8/edge_token")]
    public async Task EdgeTokens_V8Json_ReturnsTokenPerRequest(string path)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var challenge = await ConsoleTestFlow.RequestChallengeAsync(client);
        var body = "{\"challenge\":\"" + challenge + "\",\"mac\":\"AAAA\",\"token_requests\":[{\"client_id\":\"" + ConsoleTestFlow.ClientId
            + "\",\"vendor_id\":\"akamai\"},{\"client_id\":\"" + ConsoleTestFlow.SecondClientId + "\",\"vendor_id\":\"cloudflare\"}]}";

        using var response = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, path, body, DauthHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json; charset=utf-8", response.Content.Headers.ContentType?.ToString());
        var results = (await ConsoleTestRequests.ReadJsonAsync(response)).GetProperty("results");
        Assert.Equal(2, results.GetArrayLength());

        var first = results[0];
        Assert.Equal(["client_id", "vendor_id", "dtoken", "expires_in"], first.EnumerateObject().Select(property => property.Name));
        Assert.Equal(ConsoleTestFlow.ClientId, first.GetProperty("client_id").GetString());
        Assert.Equal("akamai", first.GetProperty("vendor_id").GetString());
        Assert.Equal(86400, first.GetProperty("expires_in").GetInt64());
        var token = first.GetProperty("dtoken").GetString()!;

        Assert.StartsWith("exp=", token, StringComparison.Ordinal);
        Assert.Contains("~acl=/*~data=sub=", token, StringComparison.Ordinal);
        Assert.NotEqual(token, results[1].GetProperty("dtoken").GetString());
        Assert.Equal(ConsoleTestFlow.SecondClientId, results[1].GetProperty("client_id").GetString());
        Assert.Equal("cloudflare", results[1].GetProperty("vendor_id").GetString());
    }

    [Theory]
    [InlineData("v5")]
    [InlineData("v6")]
    [InlineData("v7")]
    public async Task EdgeToken_FormVersions_ReturnSingleToken(string version)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var challenge = await ConsoleTestFlow.RequestChallengeAsync(client, version);

        using var response = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, $"/{version}/edge_token", DauthHost,
            ("challenge", challenge), ("client_id", ConsoleTestFlow.ClientId), ("ist", "false"), ("key_generation", "13"), ("system_version", "x"), ("vendor_id", "akamai"), ("mac", "AAAA")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal(["expires_in", "dtoken"], json.EnumerateObject().Select(property => property.Name));
        Assert.Equal(86400, json.GetProperty("expires_in").GetInt64());
        Assert.False(string.IsNullOrEmpty(json.GetProperty("dtoken").GetString()));
    }

    [Theory]
    [InlineData("/v8/edge_tokens")]
    [InlineData("/v8/edge_token")]
    public async Task EdgeTokens_MissingVendorId_Returns400(string path)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var challenge = await ConsoleTestFlow.RequestChallengeAsync(client);
        var body = "{\"challenge\":\"" + challenge + "\",\"token_requests\":[{\"client_id\":\"" + ConsoleTestFlow.ClientId + "\"}]}";

        using var response = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, path, body, DauthHost));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(InvalidParameterJson, await ConsoleTestRequests.BodyAsync(response));
    }

    [Theory]
    [InlineData("/v8/edge_tokens")]
    [InlineData("/v8/edge_token")]
    public async Task EdgeTokens_UnknownChallenge_Returns400ChallengeExpired(string path)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var body = "{\"challenge\":\"AAAA\",\"token_requests\":[{\"client_id\":\"" + ConsoleTestFlow.ClientId + "\",\"vendor_id\":\"llnw\"}]}";

        using var response = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, path, body, DauthHost));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal("0015", json.GetProperty("errors")[0].GetProperty("code").GetString());
    }
}
