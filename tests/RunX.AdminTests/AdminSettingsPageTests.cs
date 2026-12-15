using System.Net;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Проверки страницы настроек: секретные значения (хеш пароля администратора, сам пароль)
/// не появляются ни на странице настроек, ни на остальных страницах панели.
/// </summary>
public sealed class AdminSettingsPageTests
{
    [Fact]
    public async Task SettingsPage_ShowsMaskedSecretsAndNeverTheirValues()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var html = await client.GetStringAsync("/admin/settings");

        Assert.Contains("скрыто", html, StringComparison.Ordinal);
        Assert.Contains(SettingEntryMask, html, StringComparison.Ordinal);
        Assert.Contains("Admin:DemoMode", html, StringComparison.Ordinal);
        Assert.Contains("true", html, StringComparison.Ordinal);
        Assert.DoesNotContain(app.AdminPasswordHash, html, StringComparison.Ordinal);
        Assert.DoesNotContain(AdminTestApp.AdminPassword, html, StringComparison.Ordinal);
        Assert.DoesNotContain("pbkdf2", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OtherPages_DoNotLeakAdministratorHashOrPassword()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        foreach (var path in new[] { "/admin", "/admin/accounts", "/admin/devices", "/admin/audit", "/admin/api/status" })
        {
            var body = await client.GetStringAsync(path);
            Assert.DoesNotContain(app.AdminPasswordHash, body, StringComparison.Ordinal);
            Assert.DoesNotContain(AdminTestApp.AdminPassword, body, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task SettingsPage_IsReadOnly_NoFormsWithPost()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var html = await client.GetStringAsync("/admin/settings");

        // Единственная POST-форма на странице: выход из панели в общей шапке.
        Assert.Equal(1, CountOccurrences(html, "method=\"post\""));
        Assert.Contains("action=\"/Admin/Logout\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<input", html.Replace("<input name=\"__RequestVerificationToken\"", "<token", StringComparison.Ordinal), StringComparison.Ordinal);

        var response = await client.PostAsync("/admin/settings", new FormUrlEncodedContent(new Dictionary<string, string> { ["Admin:DemoMode"] = "true" }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private const string SettingEntryMask = "••••••••";

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        for (var index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
