using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RunX.Admin;
using RunX.Admin.Domain;
using RunX.Admin.Ports;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Публичный маршрут статуса для страницы сайта: только агрегаты без идентификаторов, ников
/// и адресов; кешируется на 10 секунд и пересчитывается не чаще раза в 5 секунд; межсайтовый
/// запрос допускается только с источника сайта; лимит с одного адреса отвечает JSON-ошибкой;
/// маршрут отвечает только на имени сервера RunX и выключен без имени.
/// </summary>
public sealed class PublicStatusTests
{
    [Fact]
    public async Task Status_ReturnsOnlyAggregates_AndAllowsCaching()
    {
        var activity = new FixedActivity(new GameActivity(
            2,
            3,
            [new GameRoomGroup("private_match_config", 1)],
            [new GameSearchGroup("regular_match_config", 2), new GameSearchGroup("x_match_config", 1)]));
        await using var app = await PublicApiTestApp.StartAsync(configureServices: services => services.AddSingleton<IGameActivity>(activity));
        using var client = app.CreateClient();
        await app.AddAccountAsync("HiddenNickname");
        await app.AddAccountAsync("SecondPlayer");
        app.AddConsole(app.Clock.UtcNow.AddSeconds(-30));
        app.AddConsole(app.Clock.UtcNow.AddSeconds(-90));
        app.AddConsole(app.Clock.UtcNow.AddHours(-3));

        using var response = await client.SendAsync(PublicApiTestApp.Header(
            PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath),
            "Origin",
            PublicApiTestApp.SiteOrigin));
        var json = await PublicApiTestApp.ReadJsonAsync(response);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("public, max-age=10", Assert.Single(response.Headers.GetValues("Cache-Control")));
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(
            ["updatedAt", "accounts", "consolesOnline", "consolesTotal", "rooms", "searching"],
            json.EnumerateObject().Select(property => property.Name));
        Assert.Equal(FixedClock.StartUtcNow.UtcDateTime, DateTime.Parse(json.GetProperty("updatedAt").GetString()!).ToUniversalTime());
        Assert.Equal(2, json.GetProperty("accounts").GetInt32());
        Assert.Equal(2, json.GetProperty("consolesOnline").GetInt32());
        Assert.Equal(3, json.GetProperty("consolesTotal").GetInt32());
        Assert.Equal(
            "private_match_config",
            Assert.Single(json.GetProperty("rooms").EnumerateArray()).GetProperty("config").GetString());
        Assert.Equal(1, json.GetProperty("rooms")[0].GetProperty("players").GetInt32());
        Assert.Equal(
            ["regular_match_config", "x_match_config"],
            json.GetProperty("searching").EnumerateArray().Select(item => item.GetProperty("config").GetString()));
        Assert.Equal([2, 1], json.GetProperty("searching").EnumerateArray().Select(item => item.GetProperty("tickets").GetInt32()));

        // В ответе нет лишнего: ни ников, ни идентификаторов аккаунтов.
        Assert.DoesNotContain("HiddenNickname", body, StringComparison.Ordinal);
        Assert.DoesNotContain("SecondPlayer", body, StringComparison.Ordinal);

        // Заголовок CORS: только источник сайта, без учётных данных.
        Assert.Equal(PublicApiTestApp.SiteOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
    }

    [Fact]
    public async Task Status_IsRecomputedNoMoreOftenThanEveryFiveSeconds()
    {
        await using var app = await PublicApiTestApp.StartAsync();
        using var client = app.CreateClient();
        await app.AddAccountAsync("FirstPlayer");

        var first = await PublicApiTestApp.ReadJsonAsync(await client.SendAsync(PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath)));
        Assert.Equal(1, first.GetProperty("accounts").GetInt32());

        await app.AddAccountAsync("SecondPlayer");
        app.Clock.Advance(TimeSpan.FromSeconds(4));
        var cached = await PublicApiTestApp.ReadJsonAsync(await client.SendAsync(PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath)));
        Assert.Equal(first.GetProperty("updatedAt").GetString(), cached.GetProperty("updatedAt").GetString());
        Assert.Equal(1, cached.GetProperty("accounts").GetInt32());

        app.Clock.Advance(TimeSpan.FromSeconds(1));
        var fresh = await PublicApiTestApp.ReadJsonAsync(await client.SendAsync(PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath)));
        Assert.Equal(app.Clock.UtcNow.UtcDateTime, DateTime.Parse(fresh.GetProperty("updatedAt").GetString()!).ToUniversalTime());
        Assert.Equal(2, fresh.GetProperty("accounts").GetInt32());
    }

    [Fact]
    public async Task Status_CountsConsolesOnlineWithinTwoMinutes()
    {
        await using var app = await PublicApiTestApp.StartAsync();
        using var client = app.CreateClient();
        app.AddConsole(app.Clock.UtcNow);
        app.AddConsole(app.Clock.UtcNow.AddSeconds(-120));
        app.AddConsole(app.Clock.UtcNow.AddSeconds(-121));
        app.AddConsole(null);

        var json = await PublicApiTestApp.ReadJsonAsync(await client.SendAsync(PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath)));

        Assert.Equal(2, json.GetProperty("consolesOnline").GetInt32());
        Assert.Equal(4, json.GetProperty("consolesTotal").GetInt32());
        Assert.Equal(0, json.GetProperty("accounts").GetInt32());
        Assert.Empty(json.GetProperty("rooms").EnumerateArray());
        Assert.Empty(json.GetProperty("searching").EnumerateArray());
    }

    [Fact]
    public async Task Status_RejectsForeignOrigin()
    {
        await using var app = await PublicApiTestApp.StartAsync();
        using var client = app.CreateClient();

        using var foreign = await client.SendAsync(PublicApiTestApp.Header(
            PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath),
            "Origin",
            "https://foreign.example.test"));
        using var none = await client.SendAsync(PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath));

        Assert.Equal(HttpStatusCode.OK, foreign.StatusCode);
        Assert.False(foreign.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.Equal(HttpStatusCode.OK, none.StatusCode);
        Assert.False(none.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Status_BeyondLimit_Gets429WithJsonError()
    {
        await using var app = await PublicApiTestApp.StartAsync(configure: settings => settings["RunX:StatusRequestsPerMinute"] = "3");
        using var client = app.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var attempt = 0; attempt < 4; attempt++)
        {
            using var response = await client.SendAsync(PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath));
            statuses.Add(response.StatusCode);
        }

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], statuses);
        using var rejected = await client.SendAsync(PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath));
        var json = await PublicApiTestApp.ReadJsonAsync(rejected);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.False(json.GetProperty("ok").GetBoolean());
        Assert.Equal(PublicApiErrors.RateLimited, json.GetProperty("error").GetString());
        Assert.Equal(PublicApiErrors.RateLimitedMessage, json.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Status_AnswersOnlyOnRunXHostName()
    {
        await using var app = await PublicApiTestApp.StartAsync();
        using var client = app.CreateClient();

        using var nintendo = await client.SendAsync(PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath, PublicApiTestApp.NintendoHost));
        using var address = await client.SendAsync(PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath, "127.0.0.1"));
        using var withPort = await client.SendAsync(PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath, PublicApiTestApp.ServerHost + ":5080"));

        // На чужом имени маршрут не существует: 404, как у всякого неизвестного пути.
        Assert.Equal(HttpStatusCode.NotFound, nintendo.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, address.StatusCode);
        Assert.Equal(HttpStatusCode.OK, withPort.StatusCode);
    }

    private sealed record FixedActivity(GameActivity Value) : IGameActivity
    {
        public Task<GameActivity> GetAsync(CancellationToken cancellationToken) => Task.FromResult(Value);
    }
}
