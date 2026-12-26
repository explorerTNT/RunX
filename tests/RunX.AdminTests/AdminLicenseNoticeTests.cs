using RunX.Admin;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Уведомление о лицензии: текст и ссылка на исходный код развёрнутой версии стоят в подвале на
/// каждой странице, включая страницу входа, и отдельным разделом на странице настроек.
/// Длинное тире (U+2014) в страницах не встречается.
/// </summary>
public sealed class AdminLicenseNoticeTests
{
    [Fact]
    public async Task Footer_ShowsNoticeAndSourceLinkOnEveryPage()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        foreach (var path in new[] { "/admin", "/admin/accounts", "/admin/consoles", "/admin/console", "/admin/settings" })
        {
            var html = await client.GetStringAsync(path);
            Assert.Contains(AdminLicense.Notice, html, StringComparison.Ordinal);
            Assert.Contains("href=\"" + AdminLicense.SourceUrl + "\"", html, StringComparison.Ordinal);
            Assert.Contains(">https://github.com/explorerTNT/RunX</a>", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task LoginPage_ShowsNoticeBeforeSignIn()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();

        var html = await client.GetStringAsync("/admin/login");

        Assert.Contains(AdminLicense.Notice, html, StringComparison.Ordinal);
        Assert.Contains(AdminLicense.SourceUrl, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SettingsPage_ExplainsLicenseInSection()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var html = await client.GetStringAsync("/admin/settings");

        Assert.Contains("Лицензия", html, StringComparison.Ordinal);
        Assert.Contains("AGPL-3.0-only", html, StringComparison.Ordinal);
        Assert.Contains("GPL-3.0", html, StringComparison.Ordinal);
        Assert.Contains(AdminLicense.SourceUrl, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pages_NeverContainEmDash()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        using var anonymous = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        Assert.DoesNotContain("\u2014", await anonymous.GetStringAsync("/admin/login"), StringComparison.Ordinal);
        foreach (var path in new[] { "/admin", "/admin/accounts", "/admin/consoles", "/admin/console", "/admin/settings", "/admin/api/status" })
        {
            var html = await client.GetStringAsync(path);
            Assert.DoesNotContain("\u2014", html, StringComparison.Ordinal);
        }
    }
}
