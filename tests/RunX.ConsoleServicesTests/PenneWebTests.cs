using System.Buffers.Text;
using System.Net;
using System.Text;
using System.Text.Json;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Канал уведомлений: регистрация отдаёт пару, токен и билет в JSON с нужными полями,
/// переселение не поддерживается, связь читает идентификатор из токена аккаунта,
/// запись идентификатора устройства в магазине отвечает пустым объектом только для имени магазина,
/// долговременное соединение открывается и остаётся открытым.
/// </summary>
public sealed class PenneWebTests
{
    private const string GodHost = "god.hac.lp1.penne.srv.nintendo.net";
    private const string ValHost = "val.hac.lp1.penne.srv.nintendo.net";
    private const string FrontlineHost = "fro-3.hac.lp1.penne.srv.nintendo.net";
    private const string ShopHost = "beach.hac.lp1.eshop.nintendo.net";

    [Fact]
    public async Task PenneIds_ReturnsPair()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, "/v1/penne_ids", "{}", GodHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal(["id", "password"], json.EnumerateObject().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal));
        Assert.StartsWith("p", json.GetProperty("id").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task NotificationTokens_ReturnsTokenForAnyId()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var pairResponse = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, "/v1/penne_ids", "{}", GodHost));
        var id = (await ConsoleTestRequests.ReadJsonAsync(pairResponse)).GetProperty("id").GetString();

        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(
                HttpMethod.Post,
                "/v1/accounts/0123456789abcdef0123456789abcdef/notification_tokens",
                "{\"id\":\"" + id + "\",\"application_id\":\"0x010000000000003e\"}",
                GodHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        var token = json.GetProperty("notification_token").GetString()!;
        Assert.Equal(36, token.Length);
        Assert.Matches("^[0-9a-f]+$", token);
    }

    [Fact]
    public async Task NotificationTokens_BodyIsReadWithoutJsonContentType()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var pairResponse = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, "/v1/penne_ids", "{}", GodHost));
        var id = (await ConsoleTestRequests.ReadJsonAsync(pairResponse)).GetProperty("id").GetString();
        // Какой заголовок ставит консоль, неизвестно: тело разбирается в любом случае.
        using var request = ConsoleTestRequests.Json(
            HttpMethod.Post, "/v1/accounts/0123456789abcdef0123456789abcdef/notification_tokens", "{\"id\":\"" + id + "\"}", GodHost)
            .WithContentType("text/plain");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("penne_id")]
    public async Task NotificationTokens_AcceptBothSpellingsOfIdentifier(string field)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        // Аккаунтные запросы прошивки называют поле penne_id, запрос билета id. Отказ проверен на консоли:
        // новая пара не заводится, консоль возвращает 2154-5401, поэтому identifier принимается любой.
        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(
                HttpMethod.Post,
                "/v1/accounts/0123456789abcdef0123456789abcdef/notification_tokens",
                "{\"" + field + "\":\"nxd00000000-0000-0000-0000-000000000000\",\"application_id\":\"0x010000000000003e\"}",
                GodHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = (await ConsoleTestRequests.ReadJsonAsync(response)).GetProperty("notification_token").GetString()!;
        Assert.Matches("^[0-9a-f]{36}$", token);
    }

    [Fact]
    public async Task NotificationTokens_WithoutId_Returns401()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(HttpMethod.Post, "/v1/accounts/0123456789abcdef0123456789abcdef/notification_tokens", "{}", GodHost));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(401, (await ConsoleTestRequests.ReadJsonAsync(response)).GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Links_ReturnsSubjectOfAccountToken()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var token = "header." + Base64Url.EncodeToString(Encoding.UTF8.GetBytes("""{"sub":"0123456789abcdef"}""")) + ".signature";

        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(HttpMethod.Post, "/v1/accounts/0123456789abcdef0123456789abcdef/links", "{\"nsa_id_token\":\"" + token + "\"}", GodHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal("0123456789abcdef", json.GetProperty("nsa_id").GetString());
    }

    [Fact]
    public async Task LinksPatch_ReturnsSameLink()
    {
        // После привязки аккаунта консоль обновляет связь методом PATCH (проверка на консоли 17 декабря 2026).
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var token = "header." + Base64Url.EncodeToString(Encoding.UTF8.GetBytes("""{"sub":"0123456789abcdef"}""")) + ".signature";

        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(HttpMethod.Patch, "/v1/accounts/0123456789abcdef0123456789abcdef/links", "{\"nsa_id_token\":\"" + token + "\"}", GodHost)
                .WithContentType("application/json-patch+json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal("0123456789abcdef", json.GetProperty("nsa_id").GetString());
    }

    [Fact]
    public async Task Immigrate_Returns404()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Post, "/v1/immigrate", GodHost));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DevicePenneIdRegister_InShop_ReturnsEmptyObject()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(
                HttpMethod.Post, "/v1/devices/0123456789abcdef/penne_id/register", "{\"penne_id\":\"p0123456789abcdef\"}", ShopHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("{}", await ConsoleTestRequests.BodyAsync(response));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(GodHost)]
    public async Task DevicePenneIdRegister_ForOtherHosts_Returns404(string? host)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        // Успех на любом имени отнял бы 404 у остальных модулей хоста.
        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(HttpMethod.Post, "/v1/devices/0123456789abcdef/penne_id/register", "{}", host));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Frontlines_ReturnsConnectionParameters()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        // Адрес канала консоль запрашивает методом GET.
        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/v1/frontlines", ValHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal(FrontlineHost, json.GetProperty("frontline_fqdn").GetString());
        // Консоль ожидает число секунд, а не строку с датой.
        Assert.Equal(JsonValueKind.Number, json.GetProperty("current_time").ValueKind);
        var parameters = json.GetProperty("persistent_connection_params_simple");
        Assert.Equal(["awake", "ignore_rst", "retry_count", "rtt_max", "sleep", "wait_sec", "wowl_timeout"], parameters.EnumerateObject().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal));
    }

    [Fact]
    public async Task LoginTickets_ReturnsTicketWithTtlHeader()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var pairResponse = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, "/v1/penne_ids", "{}", GodHost));
        var pair = await ConsoleTestRequests.ReadJsonAsync(pairResponse);

        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(
                HttpMethod.Post,
                "/v1/login_tickets",
                "{\"id\":\"" + pair.GetProperty("id").GetString() + "\",\"password\":\"" + pair.GetProperty("password").GetString() + "\"}",
                ValHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal(["expires_at", "frontline_fqdn", "issued_at", "persistent_connection_params_simple", "ticket"], json.EnumerateObject().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal));
        Assert.Equal("345600", Assert.Single(response.Headers.GetValues("X-LoginTicket-TTL")));
        Assert.Equal(JsonValueKind.Number, json.GetProperty("issued_at").ValueKind);
        Assert.Equal(JsonValueKind.Number, json.GetProperty("expires_at").ValueKind);
        Assert.Equal(json.GetProperty("issued_at").GetInt64() + 345_600, json.GetProperty("expires_at").GetInt64());
    }

    [Fact]
    public async Task LoginTickets_ForeignPair_ReturnsTicket()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        // Пара досталась от прежнего сервера: отказ консоль не преобразует в новую пару.
        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(
                HttpMethod.Post,
                "/v1/login_tickets",
                "{\"id\":\"nxd00000000-0000-0000-0000-000000000000\",\"password\":\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\"}",
                ValHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task LoginTickets_WithoutPair_Returns401()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, "/v1/login_tickets", "{}", ValHost));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Frontline_OpensAndStaysOpen()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        // При полной сборке решения тестовые хосты стартуют параллельно: запас на заголовки большой.
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var request = ConsoleTestRequests.Empty(HttpMethod.Post, "/", FrontlineHost).WithHeader("Authorization", "Bearer ticket");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/octet-stream", response.Content.Headers.ContentType?.MediaType);
        var reading = response.Content.ReadAsStringAsync(timeout.Token);
        await Task.Delay(500, timeout.Token);
        Assert.False(reading.IsCompleted);
    }

    [Fact]
    public async Task Unlink_ReturnsNewAccountIdentifier()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(
                HttpMethod.Delete, "/v1/accounts/0123456789abcdef0123456789abcdef/links", "{\"penne_id\":\"p0123456789abcdef\",\"password\":\"x\"}", GodHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(16, (await ConsoleTestRequests.ReadJsonAsync(response)).GetProperty("nsa_id").GetString()!.Length);
    }

    [Fact]
    public async Task Revoke_ReturnsOk()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Delete, "/v1/accounts/0123456789abcdef0123456789abcdef", GodHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ok", (await ConsoleTestRequests.ReadJsonAsync(response)).GetProperty("result").GetString());
    }
}
