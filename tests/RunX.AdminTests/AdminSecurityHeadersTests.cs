using System.Net;
using RunX.Admin;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Проверки заголовков безопасности на страницах, JSON и статических файлах: CSP без внешних
/// источников и без inline, запрет рамок и угадывания типа, запрет кэширования страниц.
/// </summary>
public sealed class AdminSecurityHeadersTests
{
    [Fact]
    public async Task LoginPage_CarriesSecurityHeaders()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();

        var response = await client.GetAsync("/admin/login");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertHeaders(response);
        AssertNoCache(response);
    }

    [Fact]
    public async Task JsonAndStatic_HaveSecurityHeadersAndOwnCacheRules()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();

        var json = await client.GetAsync("/admin/api/status");
        Assert.Equal(HttpStatusCode.Unauthorized, json.StatusCode);
        AssertHeaders(json);
        AssertNoCache(json);

        var css = await client.GetAsync("/admin/static/admin.css");
        Assert.Equal(HttpStatusCode.OK, css.StatusCode);
        Assert.Equal("text/css", css.Content.Headers.ContentType?.MediaType);
        AssertHeaders(css);
        Assert.StartsWith("public", css.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-inline", css.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_HasNoInlineScriptOrExternalResource()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var html = await client.GetStringAsync("/admin/accounts");

        Assert.DoesNotContain("<script>", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick=", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("style=", html, StringComparison.OrdinalIgnoreCase);

        // Единственный внешний адрес на страницах: ссылка на исходный код в уведомлении о лицензии.
        // Она ведёт наружу без передачи адреса панели и не загружает ничего в страницу.
        Assert.Contains("href=\"" + AdminLicense.SourceUrl + "\" rel=\"noopener noreferrer\"", html, StringComparison.Ordinal);
        var withoutLicenseLink = html.Replace(AdminLicense.SourceUrl, string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain("http://", withoutLicenseLink, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("https://", withoutLicenseLink, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("src=\"/admin/static/admin.js\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/admin/static/admin.css\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AuthenticatedPages_AreNotCacheable()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        foreach (var path in new[] { "/admin", "/admin/audit", "/admin/settings" })
        {
            var response = await client.GetAsync(path);
            AssertHeaders(response);
            AssertNoCache(response);
        }
    }

    // Заголовок разбирается: важны флаги, а не порядок директив.
    private static void AssertNoCache(HttpResponseMessage response)
    {
        Assert.True(response.Headers.CacheControl?.NoCache);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("no-cache", response.Headers.Pragma.ToString());
    }

    private static void AssertHeaders(HttpResponseMessage response)
    {
        var csp = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("default-src 'self'", csp, StringComparison.Ordinal);
        Assert.Contains("script-src 'self'", csp, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-inline", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-eval", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("http", csp, StringComparison.Ordinal);
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
    }
}
