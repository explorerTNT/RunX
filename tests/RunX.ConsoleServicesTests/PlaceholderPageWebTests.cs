using System.Net;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Страницы RunX на месте веб-приложений Nintendo, которые RunX не заменяет: магазин и
/// приложение Nintendo Switch Online. Страница это обычный HTML без сценариев и внешних
/// ресурсов (браузер консоли пускает только адреса из своего списка), отдаётся на своём
/// имени сервера по любому пути и с запретом кеширования; прочие имена получают 404.
/// </summary>
public sealed class PlaceholderPageWebTests
{
    [Theory]
    [InlineData("eshop.nintendo.net", "/")]
    [InlineData("eshop.nintendo.net", "/nintendo/anything")]
    [InlineData("lp1.nso.nintendo.net", "/")]
    [InlineData("runx.nintendo.com", "/switch")]
    public async Task Page_IsServedOnItsHostWithoutScripts(string host, string path)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, path, host));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(PlaceholderPage.ContentType, response.Content.Headers.ContentType?.ToString());
        Assert.True(response.Headers.CacheControl?.NoStore);
        var html = await ConsoleTestRequests.BodyAsync(response);
        Assert.Contains("<html lang=\"ru\">", html, StringComparison.Ordinal);
        Assert.Contains("тестовая страница RunX", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<link", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("src=", html, StringComparison.OrdinalIgnoreCase);
        Assert.False(html.Contains('\u2014'));
    }

    [Fact]
    public async Task ShopPage_MentionsShopAndNsoPageMentionsSubscription()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var shop = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/", "eshop.nintendo.net"));
        using var page = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/switch", "runx.nintendo.com"));
        using var nso = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/", "lp1.nso.nintendo.net"));

        Assert.Contains("Магазин Nintendo в RunX не работает", await ConsoleTestRequests.BodyAsync(shop), StringComparison.Ordinal);
        Assert.Contains("Магазин Nintendo в RunX не работает", await ConsoleTestRequests.BodyAsync(page), StringComparison.Ordinal);
        Assert.Contains("считается с действующей подпиской", await ConsoleTestRequests.BodyAsync(nso), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Head_ReturnsStatusWithoutBody()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Head, "/", "eshop.nintendo.net"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await ConsoleTestRequests.BodyAsync(response));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(ConsoleServicesTestApp.NewsHost)]
    [InlineData(ConsoleServicesTestApp.BaasHost)]
    [InlineData("nintendo.com")]
    public async Task Page_ForOtherHosts_Returns404(string? host)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/", host));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
