using System.Net;
using System.Text.Json;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Мост входа для браузера консоли. Страница открыта по обычному HTTP на адресе, разрешённом браузером,
/// и не отправляет формы: её сценарий передаёт учётные данные на сервер RunX по HTTPS и получает адрес
/// возврата консоли с кодом. Проверяется, что без адреса сервера мост выключен, что страница не
/// содержит форм и экранирует параметры, что политика содержания разрешает соединение только
/// с сервером RunX, и что межсайтовый запрос допускается только с адреса страницы.
/// </summary>
public sealed class ConsoleLoginBridgeTests
{
    public const string PageOrigin = "http://runx.google.com";

    private const string BridgeOrigin = "https://runx.example.test";
    private const string LoginPath = "/runx/console-login";

    private static ConsoleServicesTestSettings Enabled { get; } = new() { BrowserBridgeOrigin = BridgeOrigin };

    private static string PageUri(string? state = null) => ConsoleTestFlow.AuthorizeUri()
        .Replace("/connect/1.0.0/authorize", "/translate", StringComparison.Ordinal)
        .Replace(Uri.EscapeDataString(ConsoleTestFlow.State), Uri.EscapeDataString(state ?? ConsoleTestFlow.State), StringComparison.Ordinal);

    private static string LoginBody(string intent, string nickname, string password, string? repeat = null, string? state = null)
    {
        var parameters = new Dictionary<string, string>
        {
            ["client_id"] = "6ffd70c434d303c8",
            ["redirect_uri"] = ConsoleTestFlow.RedirectUri,
            ["response_type"] = "code",
            ["scope"] = "nx",
            ["state"] = state ?? ConsoleTestFlow.State,
            ["nonce"] = ConsoleTestFlow.Nonce,
        };
        var body = new Dictionary<string, object>
        {
            ["intent"] = intent,
            ["nickname"] = nickname,
            ["password"] = password,
            ["parameters"] = parameters,
        };
        if (repeat is not null)
        {
            body["passwordRepeat"] = repeat;
        }

        return System.Text.Json.JsonSerializer.Serialize(body);
    }

    private static async Task<JsonElement> PostAsync(HttpClient client, string json)
    {
        using var response = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, LoginPath, json));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ConsoleTestRequests.ReadJsonAsync(response);
    }

    [Fact]
    public async Task Bridge_IsOffWithoutOrigin()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var page = await client.GetAsync(PageUri());
        using var login = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, LoginPath, "{}"));

        Assert.Equal(HttpStatusCode.NotFound, page.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, login.StatusCode);
    }

    [Fact]
    public async Task BridgeOrigin_MustBeHttps()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => ConsoleServicesTestApp.StartAsync(new ConsoleServicesTestSettings { BrowserBridgeOrigin = "http://runx.example.test" }));

        await using var app = await ConsoleServicesTestApp.StartAsync(new ConsoleServicesTestSettings { BrowserBridgeOrigin = "https://runx.example.test/" });

        Assert.Equal("https://runx.example.test", app.Options.BrowserBridgeOrigin);
    }

    [Fact]
    public async Task Page_HasNoForms_EscapesParameters_AndAllowsOnlyRunXConnections()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync(Enabled);
        using var client = app.CreateClient();

        const string state = "state-with-markup-<script>alert(1)</script>";
        using var response = await client.GetAsync(PageUri(state));
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("connect-src " + BridgeOrigin + ";", policy, StringComparison.Ordinal);
        Assert.Contains("form-action 'none'", policy, StringComparison.Ordinal);
        Assert.Contains("script-src 'unsafe-inline'", policy, StringComparison.Ordinal);
        Assert.Contains(BridgeOrigin + LoginPath, page, StringComparison.Ordinal);
        Assert.Contains("id=\"runx-parameters\"", page, StringComparison.Ordinal);
        Assert.Contains("Вход в аккаунт RunX", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<form method=", page, StringComparison.Ordinal);
        Assert.DoesNotContain("action=", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>alert(1)</script>", page, StringComparison.Ordinal);
        Assert.Contains("\\u003Cscript\\u003E", page, StringComparison.Ordinal);
        // Запасная страница с формами предлагается только при отказе защищённого соединения.
        Assert.Contains("id=\"fallback\" hidden", page, StringComparison.Ordinal);
        Assert.Contains("href=\"/search\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_RejectsIncompleteParameters()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync(Enabled);
        using var client = app.CreateClient();

        using var response = await client.GetAsync("/translate?client_id=only");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain(BridgeOrigin, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_ReturnsConsoleCallback_AndHidesWrongPassword()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync(Enabled);
        using var client = app.CreateClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");

        var granted = await PostAsync(client, LoginBody("login", "RunXPlayer", ConsoleTestFlow.Password));
        var rejected = await PostAsync(client, LoginBody("login", "RunXPlayer", "wrong-password"));

        var location = Uri.TryCreate(granted.GetProperty("callback").GetString(), UriKind.Absolute, out var callback) ? callback : null;
        Assert.NotNull(location);
        Assert.Equal("nintendo", location!.Scheme);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", System.Web.HttpUtility.ParseQueryString(location.Query)["code"]);
        Assert.Equal(ConsoleTestFlow.State, System.Web.HttpUtility.ParseQueryString(location.Query)["state"]);
        Assert.Equal(JsonValueKind.Null, rejected.GetProperty("callback").ValueKind);
        Assert.False(string.IsNullOrEmpty(rejected.GetProperty("error").GetString()));
    }

    [Fact]
    public async Task Register_CreatesAccountAndReturnsCallback()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync(Enabled);
        using var client = app.CreateClient();

        var granted = await PostAsync(client, LoginBody("register", "FreshPlayer", ConsoleTestFlow.Password, ConsoleTestFlow.Password));
        var mismatch = await PostAsync(client, LoginBody("register", "AnotherPlayer", ConsoleTestFlow.Password, "different"));

        Assert.StartsWith("nintendo://", granted.GetProperty("callback").GetString(), StringComparison.Ordinal);
        Assert.Equal(JsonValueKind.Null, mismatch.GetProperty("callback").ValueKind);
    }

    [Fact]
    public async Task Login_RejectsMalformedRequests()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync(Enabled);
        using var client = app.CreateClient();

        using var broken = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, LoginPath, "{"));
        using var unknownIntent = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, LoginPath, LoginBody("other", "RunXPlayer", ConsoleTestFlow.Password)));
        using var badParameters = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, LoginPath,
            LoginBody("login", "RunXPlayer", ConsoleTestFlow.Password, null, "state-с-кириллицей")));
        using var slowBody = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, LoginPath, "{ \"intent\": \"login\", \"intent\": \"login\" }"));

        Assert.Equal(HttpStatusCode.BadRequest, broken.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknownIntent.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badParameters.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, slowBody.StatusCode);
    }

    [Fact]
    public async Task Preflight_IsAllowedOnlyFromPageOrigin()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync(Enabled);
        using var client = app.CreateClient();

        using var allowed = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Options, LoginPath)
            .WithHeader("Origin", PageOrigin)
            .WithHeader("Access-Control-Request-Method", "POST")
            .WithHeader("Access-Control-Request-Headers", "content-type"));
        using var foreign = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Options, LoginPath)
            .WithHeader("Origin", "https://foreign.example.test")
            .WithHeader("Access-Control-Request-Method", "POST")
            .WithHeader("Access-Control-Request-Headers", "content-type"));

        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
        Assert.Equal(PageOrigin, Assert.Single(allowed.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.True(foreign.Headers.Contains("Access-Control-Allow-Origin") is false);
    }
}
