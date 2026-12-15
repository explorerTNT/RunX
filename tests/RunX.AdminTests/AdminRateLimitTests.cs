using System.Net;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Проверки ограничения скорости: попытки входа с одного адреса сверх лимита получают 429,
/// при этом чтение страниц остаётся доступным.
/// </summary>
public sealed class AdminRateLimitTests
{
    [Fact]
    public async Task LoginAttempts_BeyondLimit_Get429()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        var page = await client.GetStringAsync("/admin/login");
        var token = AdminTestApp.ReadAntiforgeryToken(page);
        var statuses = new List<HttpStatusCode>();

        for (var attempt = 0; attempt < app.Options.LoginRequestsPerMinute + 2; attempt++)
        {
            var response = await client.PostAsync("/admin/login", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["name"] = "nobody",
                ["password"] = AdminTestApp.AdminPassword,
                [AdminTestApp.AntiforgeryField] = token,
            }));
            statuses.Add(response.StatusCode);
        }

        Assert.Equal(app.Options.LoginRequestsPerMinute, statuses.Count(status => status == HttpStatusCode.OK));
        Assert.Equal(2, statuses.Count(status => status == HttpStatusCode.TooManyRequests));
        Assert.DoesNotContain(HttpStatusCode.Redirect, statuses);

        var stillReadable = await client.GetAsync("/admin/login");
        Assert.Equal(HttpStatusCode.OK, stillReadable.StatusCode);
    }

    [Fact]
    public async Task RejectedAttempt_SaysTooManyRequestsInRussian()
    {
        await using var app = await AdminTestApp.StartAsync(configure: settings => settings["Admin:LoginRequestsPerMinute"] = "1");
        using var client = app.CreateClient();
        var page = await client.GetStringAsync("/admin/login");
        var token = AdminTestApp.ReadAntiforgeryToken(page);
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["name"] = "nobody",
            ["password"] = "x",
            [AdminTestApp.AntiforgeryField] = token,
        });

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/admin/login", form)).StatusCode);
        var rejected = await client.PostAsync("/admin/login", form);

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Contains("Слишком много запросов", await AdminTestApp.BodyAsync(rejected), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ValidLogin_WithinLimit_Succeeds()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();

        var response = await AdminTestApp.LoginAsync(client);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/admin", response.Headers.Location?.OriginalString);
    }
}
