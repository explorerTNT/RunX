using System.Net;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Сквозные проверки dragons: подтверждение права на онлайн пустым 200, состояние переноса
/// и пустые списки лицензий в JSON, пустой 200 на неизвестные POST и PUT только для имён
/// серверов dragons и 404 для остальных методов.
/// </summary>
public sealed class DragonsWebTests
{
    private const string DragonsHost = ConsoleServicesTestApp.DragonsHost;
    private const string ValHost = "val.hac.lp1.penne.srv.nintendo.net";
    private const string JsonContentType = "application/json; charset=utf-8";

    [Theory]
    [InlineData("v1")]
    [InlineData("v2")]
    public async Task Exercise_ReturnsEmpty200(string version)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var body = "{\"elicense_ids\":[\"0123456789abcdef0123456789abcdef\"],\"account_ids\":[\"0123456789abcdef\"]}";

        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(HttpMethod.Post, $"/{version}/elicenses/exercise", body, DragonsHost)
                .WithHeader("DeviceAuthorization", "Bearer header.payload.signature"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(string.Empty, await ConsoleTestRequests.BodyAsync(response));
        Assert.Null(response.Content.Headers.ContentType);
    }

    [Theory]
    [InlineData("v1")]
    [InlineData("v2")]
    public async Task MigrationState_ReturnsCompletedAndNone(string version)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, $"/{version}/elicenses/migration_state", DragonsHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonContentType, response.Content.Headers.ContentType?.ToString());
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("{\"state\":\"COMPLETED\",\"migration_state\":\"NONE\"}", await ConsoleTestRequests.BodyAsync(response));
    }

    [Theory]
    [InlineData("v1")]
    [InlineData("v2")]
    public async Task PublishElicenseArchives_ReturnsEmptyList(string version)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(HttpMethod.Post, $"/{version}/elicense_archives/publish", "{\"challenge\":\"0123456789abcdef\",\"certificate\":\"AAAA\"}", DragonsHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonContentType, response.Content.Headers.ContentType?.ToString());
        Assert.Equal("{\"elicense_archives\":[]}", await ConsoleTestRequests.BodyAsync(response));
    }

    [Theory]
    [InlineData("v1")]
    [InlineData("v2")]
    public async Task PublishDeviceLinkedElicenses_ReturnsEmptyList(string version)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(
            ConsoleTestRequests.Empty(HttpMethod.Post, $"/{version}/rights/publish_device_linked_elicenses", DragonsHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonContentType, response.Content.Headers.ContentType?.ToString());
        Assert.Equal("{\"elicenses\":[]}", await ConsoleTestRequests.BodyAsync(response));
    }

    [Fact]
    public async Task PutPenneId_RegisterDevice_ReturnsEmptyObject()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(HttpMethod.Put, "/v2/penne_id", "{\"penne_id\":\"p0123456789abcdef\"}", DragonsHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonContentType, response.Content.Headers.ContentType?.ToString());
        Assert.Equal("{}", await ConsoleTestRequests.BodyAsync(response));
    }

    [Fact]
    public async Task PostPenneId_ReturnsPairAcceptedByPenne()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, "/v2/penne_id", "{}", DragonsHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonContentType, response.Content.Headers.ContentType?.ToString());
        var pair = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal(["id", "password"], pair.EnumerateObject().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal));
        using var ticket = await client.SendAsync(
            ConsoleTestRequests.Json(
                HttpMethod.Post,
                "/v1/login_tickets",
                "{\"id\":\"" + pair.GetProperty("id").GetString() + "\",\"password\":\"" + pair.GetProperty("password").GetString() + "\"}",
                ValHost));
        Assert.Equal(HttpStatusCode.OK, ticket.StatusCode);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    public async Task UnknownRoute_ForDragonsHost_ReturnsEmpty200(string method)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(new HttpMethod(method), "/v2/contents_authorization_token_for_aauth/issue", "{\"elicense_id\":\"x\",\"na_id\":\"y\"}", DragonsHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(string.Empty, await ConsoleTestRequests.BodyAsync(response));
        Assert.Null(response.Content.Headers.ContentType);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("DELETE")]
    [InlineData("PATCH")]
    public async Task UnknownRoute_OtherMethods_Returns404(string method)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(
            ConsoleTestRequests.Empty(new HttpMethod(method), "/v2/elicenses/unknown_route", DragonsHost));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(ConsoleServicesTestApp.AauthHost)]
    [InlineData(ConsoleServicesTestApp.DauthHost)]
    public async Task UnknownPost_ForOtherHosts_Returns404(string? host)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        // Пустой 200 на любой POST отнял бы 404 у панели администратора и будущих модулей.
        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Post, "/v2/elicenses/exercise/unknown", host));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Exercise_GetInsteadOfPost_Returns404()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        // Другой метод на известном маршруте dragons тоже даёт 404, а не 405.
        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/v2/elicenses/exercise", DragonsHost));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
