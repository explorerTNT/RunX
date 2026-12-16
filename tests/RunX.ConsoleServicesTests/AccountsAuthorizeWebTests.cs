using System.Net;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Сквозные проверки страницы входа сервера аккаунтов: страница отдаёт HTML с формами
/// входа и регистрации и скрытым маркером защиты, вход с верными реквизитами возвращает
/// 302 на адрес консоли с кодом и состоянием, неверный пароль возвращает ту же страницу
/// с сообщением и кодом 200, запрос без маркера защиты отклоняется.
/// </summary>
public sealed class AccountsAuthorizeWebTests
{
    private const string AccountsHost = ConsoleServicesTestApp.AccountsHost;
    private const string TextHtml = "text/html; charset=utf-8";

    [Fact]
    public async Task AuthorizePage_ReturnsHtmlWithFormsAndHiddenParameters()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var browser = app.CreateBrowserClient();

        var page = await browser.GetStringAsync(ConsoleTestFlow.AuthorizeUri());

        Assert.Contains("<html lang=\"ru\">", page, StringComparison.Ordinal);
        Assert.Contains("<meta charset=\"utf-8\">", page, StringComparison.Ordinal);
        Assert.Equal(2, Count(page, "<form method=\"post\" action=\"/connect/1.0.0/authorize\">"));
        Assert.Contains("name=\"nickname\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"password\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"passwordRepeat\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"action\" value=\"login\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"action\" value=\"register\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"state\" value=\"" + ConsoleTestFlow.State + "\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"redirect_uri\" value=\"nintendo://account.nx.sys\"", page, StringComparison.Ordinal);
        Assert.Contains("Вход в аккаунт RunX", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", page, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("http://", page, StringComparison.Ordinal);
        Assert.DoesNotContain("https://", page, StringComparison.Ordinal);
        Assert.False(page.Contains('\u2014'));

        // Маркер защиты от подделки запроса лежит в скрытом поле.
        Assert.Equal(2, Count(page, "name=\"" + ConsoleServicesTestApp.AntiforgeryField + "\""));
    }

    [Fact]
    public async Task AuthorizePage_SetsAntiforgeryCookie()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var handler = new HttpClientHandler { CookieContainer = new CookieContainer(), UseCookies = true, AllowAutoRedirect = false };
        using var browser = new HttpClient(handler) { BaseAddress = app.BaseAddress };

        await browser.GetStringAsync(ConsoleTestFlow.AuthorizeUri());

        Assert.NotEmpty(handler.CookieContainer.GetCookies(app.BaseAddress));
    }

    [Fact]
    public async Task SignIn_WithValidCredentials_RedirectsToConsoleWithCodeAndState()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var browser = app.CreateBrowserClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");

        var code = await ConsoleTestFlow.SignInOnPageAsync(browser, "RunXPlayer", ConsoleTestFlow.Password);

        Assert.Matches("^[A-Za-z0-9_-]{43}$", code);
    }

    [Fact]
    public async Task SignIn_RedirectCarriesCodeStateAndSessionStateInQueryAndFragment()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var browser = app.CreateBrowserClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var page = await browser.GetStringAsync(ConsoleTestFlow.AuthorizeUri());

        using var response = await browser.PostAsync(
            "/connect/1.0.0/authorize",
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
        Assert.Equal(ConsoleTestFlow.RedirectUri[(ConsoleTestFlow.RedirectUri.IndexOf("://", StringComparison.Ordinal) + 3)..], location.Authority);
        Assert.Equal(ConsoleTestFlow.State, location.Query["state"]);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", location.Query["code"]);
        Assert.Matches("^[A-Za-z0-9_-]{22}$", location.Query["session_state"]);
        Assert.Equal(location.Query["code"], location.Fragment["code"]);
        Assert.Equal(location.Query["state"], location.Fragment["state"]);
        Assert.Equal(location.Query["session_state"], location.Fragment["session_state"]);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData("RunXPlayer", "wrong-password-123")]
    [InlineData("nobody", ConsoleTestFlow.Password)]
    public async Task SignIn_WithWrongCredentials_ShowsSamePageWithMessage(string nickname, string password)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var browser = app.CreateBrowserClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var page = await browser.GetStringAsync(ConsoleTestFlow.AuthorizeUri());

        using var response = await browser.PostAsync(
            "/connect/1.0.0/authorize",
            ConsoleTestRequests.FormContent(
                (ConsoleServicesTestApp.AntiforgeryField, ConsoleTestRequests.ReadAntiforgeryToken(page)),
                ("action", "login"),
                ("nickname", nickname),
                ("password", password),
                ("client_id", "6ffd70c434d303c8"),
                ("redirect_uri", ConsoleTestFlow.RedirectUri),
                ("response_type", "code"),
                ("scope", "nx"),
                ("state", ConsoleTestFlow.State)));

        // Код 200 и одна и та же страница: не раскрывает, существует ли ник.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(TextHtml, response.Content.Headers.ContentType?.ToString());
        var html = await ConsoleTestRequests.BodyAsync(response);
        Assert.Contains(AccountAuthorizationService.InvalidCredentialsMessage, html, StringComparison.Ordinal);
        Assert.Contains("<form method=\"post\" action=\"/connect/1.0.0/authorize\">", html, StringComparison.Ordinal);
        Assert.Contains("value=\"" + nickname + "\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(password, html, StringComparison.Ordinal);
        Assert.Contains("name=\"state\" value=\"" + ConsoleTestFlow.State + "\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Post_WithoutAntiforgeryToken_IsRejected()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var browser = app.CreateBrowserClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        await browser.GetStringAsync(ConsoleTestFlow.AuthorizeUri());

        using var missing = await browser.PostAsync(
            "/connect/1.0.0/authorize",
            ConsoleTestRequests.FormContent(("action", "login"), ("nickname", "RunXPlayer"), ("password", ConsoleTestFlow.Password)));
        using var forged = await browser.PostAsync(
            "/connect/1.0.0/authorize",
            ConsoleTestRequests.FormContent(
                (ConsoleServicesTestApp.AntiforgeryField, "CfDJ8-forged-token-value"),
                ("action", "login"),
                ("nickname", "RunXPlayer"),
                ("password", ConsoleTestFlow.Password)));

        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        Assert.Contains("маркером", await ConsoleTestRequests.BodyAsync(missing), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Register_CreatesAccountAndRedirectsWithCode()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var browser = app.CreateBrowserClient();
        var page = await browser.GetStringAsync(ConsoleTestFlow.AuthorizeUri());

        using var response = await browser.PostAsync(
            "/connect/1.0.0/authorize",
            ConsoleTestRequests.FormContent(
                (ConsoleServicesTestApp.AntiforgeryField, ConsoleTestRequests.ReadAntiforgeryToken(page)),
                ("action", "register"),
                ("nickname", "FreshPlayer"),
                ("password", ConsoleTestFlow.Password),
                ("passwordRepeat", ConsoleTestFlow.Password),
                ("client_id", "6ffd70c434d303c8"),
                ("redirect_uri", ConsoleTestFlow.RedirectUri),
                ("response_type", "code"),
                ("scope", "nx"),
                ("state", ConsoleTestFlow.State)));

        Assert.Equal(ConsoleTestFlow.State, ConsoleTestFlow.ParseRedirect(await ConsoleTestFlow.ReadRedirectAsync(response)).Query["state"]);

        // Аккаунт создан: вход по заданному паролю проходит.
        var code = await ConsoleTestFlow.SignInOnPageAsync(browser, "FreshPlayer", ConsoleTestFlow.Password);
        Assert.False(string.IsNullOrEmpty(code));
    }

    [Fact]
    public async Task Register_WithErrors_ShowsPageWithMessage()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var browser = app.CreateBrowserClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "Taken");
        var page = await browser.GetStringAsync(ConsoleTestFlow.AuthorizeUri());
        var token = ConsoleTestRequests.ReadAntiforgeryToken(page);

        using var mismatch = await browser.PostAsync("/connect/1.0.0/authorize", ConsoleTestRequests.FormContent(
            (ConsoleServicesTestApp.AntiforgeryField, token), ("action", "register"), ("nickname", "Fresh"),
            ("password", ConsoleTestFlow.Password), ("passwordRepeat", "another-passphrase"), ("client_id", "c"),
            ("redirect_uri", ConsoleTestFlow.RedirectUri), ("response_type", "code")));
        using var taken = await browser.PostAsync("/connect/1.0.0/authorize", ConsoleTestRequests.FormContent(
            (ConsoleServicesTestApp.AntiforgeryField, token), ("action", "register"), ("nickname", "taken"),
            ("password", ConsoleTestFlow.Password), ("passwordRepeat", ConsoleTestFlow.Password), ("client_id", "c"),
            ("redirect_uri", ConsoleTestFlow.RedirectUri), ("response_type", "code")));

        Assert.Equal(HttpStatusCode.OK, mismatch.StatusCode);
        Assert.Contains("Пароли не совпадают.", await ConsoleTestRequests.BodyAsync(mismatch), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, taken.StatusCode);
        Assert.Contains("Этот ник уже занят.", await ConsoleTestRequests.BodyAsync(taken), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/connect/1.0.0/authorize?client_id=c&redirect_uri=https%3A%2F%2Fevil.example%2F&response_type=code")]
    [InlineData("/connect/1.0.0/authorize?client_id=c&redirect_uri=nintendo%3A%2F%2Faccount.nx.sys&response_type=token")]
    [InlineData("/connect/1.0.0/authorize")]
    public async Task AuthorizePage_WithInvalidRequest_Returns400(string path)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var browser = app.CreateBrowserClient();

        using var response = await browser.GetAsync(path);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Запрос не принят", await ConsoleTestRequests.BodyAsync(response), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Submit_BeyondRateLimit_Gets429()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync(new ConsoleServicesTestSettings { PageRequestsPerMinute = 2 });
        using var browser = app.CreateBrowserClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var page = await browser.GetStringAsync(ConsoleTestFlow.AuthorizeUri());
        var content = ConsoleTestRequests.FormContent(
            (ConsoleServicesTestApp.AntiforgeryField, ConsoleTestRequests.ReadAntiforgeryToken(page)),
            ("action", "login"), ("nickname", "RunXPlayer"), ("password", ConsoleTestFlow.Password),
            ("client_id", "c"), ("redirect_uri", ConsoleTestFlow.RedirectUri), ("response_type", "code"));
        var statuses = new List<HttpStatusCode>();

        for (var attempt = 0; attempt < 4; attempt++)
        {
            using var response = await browser.PostAsync("/connect/1.0.0/authorize", content);
            statuses.Add(response.StatusCode);
        }

        // Отправка формы ограничена политикой скорости панели: две укладываются в лимит, остальные отклоняются.
        Assert.Equal([HttpStatusCode.Redirect, HttpStatusCode.Redirect, HttpStatusCode.TooManyRequests, HttpStatusCode.TooManyRequests], statuses);
    }

    private static int Count(string text, string value)
    {
        var count = 0;
        for (var index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + 1, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
