using System.Net;
using Microsoft.Extensions.DependencyInjection;
using RunX.Admin;
using RunX.Admin.Domain;
using RunX.Admin.Ports;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Сквозные проверки входа и авторизации: анонимный пользователь перенаправляется на вход
/// со страниц и получает 401 на JSON, вход по правильному паролю работает, по неверному нет,
/// cookie имеет защитные атрибуты, выход завершает сессию, все страницы открываются.
/// </summary>
public sealed class AdminWebTests
{
    [Fact]
    public async Task Anonymous_PageRequest_RedirectsToLogin()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();

        var response = await client.GetAsync("/admin/accounts");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location ?? throw new InvalidOperationException("Нет перенаправления.");
        Assert.StartsWith("/admin/login", location.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains("ReturnUrl=%2Fadmin%2Faccounts", location.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Anonymous_JsonRequest_Gets401WithoutRedirect()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();

        var response = await client.GetAsync("/admin/api/status");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Empty(await AdminTestApp.BodyAsync(response));
    }

    [Fact]
    public async Task Anonymous_RootAndOtherPages_RedirectToLogin()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();

        foreach (var path in new[] { "/admin", "/admin/devices", "/admin/sessions", "/admin/sessions/tickets", "/admin/rooms", "/admin/audit", "/admin/settings" })
        {
            var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.StartsWith("/admin/login", RedirectTarget(response), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Login_WithWrongPassword_DoesNotAuthenticate()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();

        var response = await AdminTestApp.LoginAsync(client, AdminTestApp.WrongPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await AdminTestApp.BodyAsync(response);
        Assert.Contains("Неверное имя или пароль.", body, StringComparison.Ordinal);
        Assert.DoesNotContain(AdminTestApp.WrongPassword, body, StringComparison.Ordinal);
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(cookie => cookie.StartsWith(AdminAuthentication.CookieName, StringComparison.Ordinal)));

        var page = await client.GetAsync("/admin");
        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
    }

    // Адрес перенаправления: путь с запросом, без схемы и хоста.
    private static string RedirectTarget(HttpResponseMessage response)
    {
        if (response.Headers.Location is not { } location)
        {
            throw new InvalidOperationException("Нет перенаправления.");
        }

        return location.IsAbsoluteUri ? location.PathAndQuery : location.OriginalString;
    }

    [Fact]
    public async Task Login_WithWrongPassword_ForUnknownName_IsRejectedToo()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();

        var response = await AdminTestApp.LoginAsync(client, AdminTestApp.AdminPassword, name: "nobody");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Неверное имя или пароль.", await AdminTestApp.BodyAsync(response), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_WithCorrectPassword_SetsProtectedCookieAndAuditsLogin()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();

        var response = await AdminTestApp.LoginAsync(client);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/admin", response.Headers.Location?.OriginalString);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), value => value.StartsWith(AdminAuthentication.CookieName, StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secure", cookie, StringComparison.OrdinalIgnoreCase);

        var overview = await client.GetAsync("/admin");
        Assert.Equal(HttpStatusCode.OK, overview.StatusCode);
        var audit = await app.Services.GetRequiredService<IAuditLog>().QueryAsync(new AuditFilter(AdminName: AdminTestApp.AdminName, Action: AdminActions.Login), new PageRequest(), CancellationToken.None);
        var entry = Assert.Single(audit.Items);
        Assert.Equal(AdminTestApp.AdminName, entry.AdminName);
        Assert.Equal("127.0.0.0", entry.IpPrefix);
    }

    [Fact]
    public async Task Login_IgnoresExternalReturnUrl()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();

        var response = await AdminTestApp.LoginAsync(client, returnUrl: "https://evil.example/");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/admin", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Login_FollowsLocalReturnUrl()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();

        var response = await AdminTestApp.LoginAsync(client, returnUrl: "/admin/rooms");

        Assert.Equal("/admin/rooms", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Authenticated_EveryPageRendersAndJsonStatusReturnsCounters()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        foreach (var path in new[] { "/admin", "/admin/accounts", "/admin/accounts?q=Игрок", "/admin/devices", "/admin/sessions", "/admin/sessions/tickets", "/admin/rooms", "/admin/audit?admin=owner", "/admin/settings" })
        {
            var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("text/html", response.Content.Headers.ContentType?.MediaType, StringComparison.Ordinal);
        }

        var status = await client.GetAsync("/admin/api/status");
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        var json = await AdminTestApp.BodyAsync(status);
        Assert.Contains("\"isHealthy\":true", json, StringComparison.Ordinal);
        Assert.Contains("\"accounts\":40", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Logout_RequiresPostAndEndsSession()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var page = await client.GetStringAsync("/admin");
        var logout = await client.PostAsync("/admin/logout", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            [AdminTestApp.AntiforgeryField] = AdminTestApp.ReadAntiforgeryToken(page),
        }));
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        var after = await client.GetAsync("/admin");
        Assert.Equal(HttpStatusCode.Redirect, after.StatusCode);
        Assert.StartsWith("/admin/login", RedirectTarget(after), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PageBeyondLastPage_RendersEmptyListWithoutError()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var response = await client.GetAsync("/admin/accounts?p=9999");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Аккаунты не найдены.", await AdminTestApp.BodyAsync(response), StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvalidIdentifier_Returns404()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var response = await client.GetAsync("/admin/accounts/details/not-a-guid");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
