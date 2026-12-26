using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RunX.Admin;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Правила запуска публичных маршрутов: источник сайта обязан быть адресом по https без пути
/// (по умолчанию страница проекта на GitHub Pages), имя сервера задаётся одним именем; без имени
/// сервера маршрутов нет; отказ за пределом лимита панели остаётся текстом панели.
/// </summary>
public sealed class PublicApiOptionsTests
{
    [Fact]
    public async Task AddPublicApi_UsesSiteDefaults_AndTrimsTrailingSlash()
    {
        await using var app = await PublicApiTestApp.StartAsync(configure: settings =>
        {
            settings["RunX:PublicSiteOrigin"] = " https://site.example.test/ ";
            settings.Remove("RunX:StatusRequestsPerMinute");
        });

        Assert.Equal("https://site.example.test", app.Options.PublicSiteOrigin);
        Assert.Equal(PublicApiTestApp.ServerHost, app.Options.ServerHost);
        Assert.Equal(30, app.Options.StatusRequestsPerMinute);
        Assert.Equal(5, app.Options.RegistrationsPerMinute);
    }

    [Fact]
    public async Task AddPublicApi_WithoutSiteOrigin_UsesGitHubPages()
    {
        await using var app = await PublicApiTestApp.StartAsync(configure: settings => settings.Remove("RunX:PublicSiteOrigin"));

        Assert.Equal(PublicApiOptions.DefaultSiteOrigin, app.Options.PublicSiteOrigin);
    }

    [Theory]
    [InlineData("http://site.example.test")]
    [InlineData("https://site.example.test/page")]
    [InlineData("https://site.example.test?x=1")]
    [InlineData("https://user@site.example.test")]
    [InlineData("site.example.test")]
    public void AddPublicApi_RejectsOriginThatIsNotHttpsSource(string origin)
    {
        var error = Assert.Throws<InvalidOperationException>(() => StartCore(settings => settings["RunX:PublicSiteOrigin"] = origin));

        Assert.Contains("RunX:PublicSiteOrigin", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://runx.example.com")]
    [InlineData("runx.example.com/")]
    [InlineData("runx.example.com:443")]
    public void AddPublicApi_RejectsServerHostWithSchemePathOrPort(string host)
    {
        var error = Assert.Throws<InvalidOperationException>(() => StartCore(settings => settings["RunX:ServerHost"] = host));

        Assert.Contains("RunX:ServerHost", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublicApi_IsOffWithoutServerHost()
    {
        await using var app = await PublicApiTestApp.StartAsync(configure: settings => settings["RunX:ServerHost"] = "");
        using var client = app.CreateClient();

        using var status = await client.SendAsync(PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath));
        using var register = await client.SendAsync(PublicApiTestApp.Json(HttpMethod.Post, PublicApiTestApp.RegisterPath, "{}"));

        Assert.Equal(string.Empty, app.Options.ServerHost);
        Assert.Equal(HttpStatusCode.NotFound, status.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, register.StatusCode);
    }

    [Fact]
    public async Task Panel_KeepsItsOwnRejectionText_BeyondItsLimit()
    {
        await using var app = await PublicApiTestApp.StartAsync(configure: settings => settings["Admin:LoginRequestsPerMinute"] = "1");
        using var client = app.CreateClient();

        var statuses = new List<HttpStatusCode>();
        var bodies = new List<string>();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var response = await client.PostAsync("/admin/login", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["name"] = "nobody",
                ["password"] = "x",
            }));
            statuses.Add(response.StatusCode);
            bodies.Add(await response.Content.ReadAsStringAsync());
        }

        // Первая попытка отклонена формой (нет маркера защиты), вторая: за пределом лимита, текстом панели.
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[1]);
        Assert.Contains("Слишком много запросов", bodies[1], StringComparison.Ordinal);
    }

    // Ошибка настроек возникает при подключении сервисов, до запуска хоста.
    private static void StartCore(Action<IDictionary<string, string?>> configure)
    {
        var builder = WebApplication.CreateBuilder();
        var configuration = (ConfigurationManager)builder.Configuration;
        configuration.Sources.Clear();
        var settings = new Dictionary<string, string?>
        {
            ["RunX:ServerHost"] = PublicApiTestApp.ServerHost,
            ["RunX:PublicSiteOrigin"] = PublicApiTestApp.SiteOrigin,
        };
        configure(settings);
        configuration.AddInMemoryCollection(settings);

        builder.Services.AddAdmin(configuration);
        builder.Services.AddPublicApi(configuration);
    }
}
