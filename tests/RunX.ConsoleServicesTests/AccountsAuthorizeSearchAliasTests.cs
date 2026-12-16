using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Страница входа для браузера консоли. Браузер пускает только адреса из своего списка, среди них
/// адрес поиска Google по обычному HTTP, поэтому модуль заменяет адрес страницы на путь
/// <c>/search</c> с параметрами запроса авторизации. Переход по адресу отправки формы тоже должен
/// проходить список браузера, поэтому формы страницы, открытой по этому пути, отправляются на тот же
/// путь со знаком вопроса, а не на обычный путь страницы входа.
/// </summary>
public sealed class AccountsAuthorizeSearchAliasTests
{
    private const string FormTag = "<form method=\"post\" action=\"/search?runx\">";

    private static string SearchPageUri() => ConsoleTestFlow.AuthorizeUri().Replace(
        "/connect/1.0.0/authorize", "/search", StringComparison.Ordinal);

    [Fact]
    public async Task SearchAliasPage_PostsFormsBackToSearch_AndSignInRedirectsToConsoleWithCode()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var browser = app.CreateBrowserClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");

        var page = await browser.GetStringAsync(SearchPageUri());

        Assert.Contains("<html lang=\"ru\">", page, StringComparison.Ordinal);
        Assert.Equal(2, Count(page, FormTag));
        Assert.DoesNotContain("action=\"/connect/1.0.0/authorize\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"redirect_uri\" value=\"" + ConsoleTestFlow.RedirectUri + "\"", page, StringComparison.Ordinal);
        Assert.Contains("Вход в аккаунт RunX", page, StringComparison.Ordinal);
        Assert.DoesNotContain("https://", page, StringComparison.Ordinal);

        using var response = await browser.PostAsync(
            "/search?runx",
            ConsoleTestRequests.FormContent(
                (ConsoleServicesTestApp.AntiforgeryField, ConsoleTestRequests.ReadAntiforgeryToken(page)),
                ("action", "login"),
                ("nickname", "RunXPlayer"),
                ("password", ConsoleTestFlow.Password),
                ("client_id", "6ffd70c434d303c8"),
                ("redirect_uri", ConsoleTestFlow.RedirectUri),
                ("response_type", "code"),
                ("scope", "nx"),
                ("state", ConsoleTestFlow.State),
                ("nonce", ConsoleTestFlow.Nonce)));

        var location = ConsoleTestFlow.ParseRedirect(await ConsoleTestFlow.ReadRedirectAsync(response));
        Assert.Equal("nintendo", location.Scheme);
        Assert.Equal(ConsoleTestFlow.State, location.Query["state"]);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", location.Query["code"]);
    }

    [Fact]
    public async Task AuthorizePage_KeepsItsOwnFormAction()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var browser = app.CreateBrowserClient();

        var page = await browser.GetStringAsync(ConsoleTestFlow.AuthorizeUri());

        Assert.Equal(2, Count(page, "<form method=\"post\" action=\"/connect/1.0.0/authorize\">"));
        Assert.DoesNotContain(FormTag, page, StringComparison.Ordinal);
    }

    private static int Count(string text, string value)
    {
        var count = 0;
        for (var index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
