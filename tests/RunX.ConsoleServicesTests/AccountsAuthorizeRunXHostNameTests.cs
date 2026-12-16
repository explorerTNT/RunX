using System.Net;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Страницу входа открывает браузер консоли. Модуль заменяет в адресе страницы имя сервера
/// Nintendo на имя RunX, поэтому запрос страницы и отправку формы браузер шлёт с именем RunX
/// в заголовке Host. Маршруты accounts не привязаны к имени Nintendo: страница открывается
/// и вход заканчивается адресом возврата консоли с кодом.
/// </summary>
public sealed class AccountsAuthorizeRunXHostNameTests
{
    private const string RunXHost = "runx.91.199.147.209.sslip.io";

    [Fact]
    public async Task AuthorizePage_AndSignIn_AreServedUnderRunXHostName()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var handler = new HttpClientHandler { CookieContainer = new CookieContainer(), UseCookies = true, AllowAutoRedirect = false };
        using var browser = new HttpClient(handler) { BaseAddress = app.BaseAddress };
        browser.DefaultRequestHeaders.Host = RunXHost;
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");

        var page = await browser.GetStringAsync(ConsoleTestFlow.AuthorizeUri());

        Assert.Contains("<html lang=\"ru\">", page, StringComparison.Ordinal);
        Assert.Contains("Вход в аккаунт RunX", page, StringComparison.Ordinal);
        Assert.Contains("name=\"redirect_uri\" value=\"" + ConsoleTestFlow.RedirectUri + "\"", page, StringComparison.Ordinal);

        // Адрес возврата консоли остаётся прежним: его узнаёт апплет по своей записи, в сеть он не идёт.
        var code = await ConsoleTestFlow.SignInOnPageAsync(browser, "RunXPlayer", ConsoleTestFlow.Password);

        Assert.Matches("^[A-Za-z0-9_-]{43}$", code);
    }
}
