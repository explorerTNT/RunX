using System.Net;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Единый вход сервера аккаунтов: запрос <c>POST /connect/1.0.0/authorize</c> с токеном
/// доступа выдаёт код авторизации для клиента аппарата (адрес возврата и состояние из
/// запроса), параметры принимаются формой, строкой запроса и JSON, токен проверяется
/// по подписи, чужой адрес возврата и неверный токен отклоняются. Маркер защиты формы
/// такому запросу не нужен, отправка формы без маркера по-прежнему отклоняется.
/// </summary>
public sealed class AccountsSingleSignOnWebTests
{
    /// <summary>Клиент лицензий из открытого описания клиентов консоли.</summary>
    private const string LicenseClientId = "48d6d1f020427ad7";

    private const string LicenseRedirect = "nintendo://e-license.nx.sys";

    private const string State = "sso-state-0123456789";

    private const string Nonce = "sso-nonce-fedcba98";

    [Theory]
    [InlineData("form")]
    [InlineData("query")]
    [InlineData("json")]
    public async Task Authorize_WithAccessToken_RedirectsToRequestedClient(string variant)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var browser = app.CreateBrowserClient();
        using var client = app.CreateClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var accessToken = await AccessTokenAsync(browser, client);

        using var response = await client.SendAsync(Request(variant, accessToken));

        var location = ConsoleTestFlow.ParseRedirect(await ConsoleTestFlow.ReadRedirectAsync(response));
        Assert.Equal("nintendo", location.Scheme);
        Assert.Equal("e-license.nx.sys", location.Authority);
        Assert.Equal(State, location.Fragment["state"]);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", location.Fragment["code"]);
        Assert.Empty(location.Query);
        Assert.True(response.Headers.CacheControl?.NoStore);

        // Код обменивается на токены клиента аппарата: токен доступа выпущен для его аудитории.
        using var exchanged = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/connect/1.0.0/api/token", ConsoleServicesTestApp.AccountsHost,
            ("grant_type", "authorization_code"), ("code", location.Fragment["code"]), ("client_id", LicenseClientId), ("redirect_uri", LicenseRedirect)));
        Assert.Equal(HttpStatusCode.OK, exchanged.StatusCode);
        var issued = ConsoleJwt.Payload((await ConsoleTestRequests.ReadJsonAsync(exchanged)).GetProperty("access_token").GetString()!);
        Assert.Equal(LicenseClientId, issued.GetProperty("aud").GetString());
    }

    // Так консоль спрашивает единый вход для магазина: код и идентификатор, с nonce и prompt.
    [Fact]
    public async Task Authorize_HybridResponse_RedirectsWithCodeIdTokenAndState()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var browser = app.CreateBrowserClient();
        using var client = app.CreateClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var accessToken = await AccessTokenAsync(browser, client);
        var request = ConsoleTestRequests.Form(HttpMethod.Post, "/connect/1.0.0/authorize", ConsoleServicesTestApp.AccountsHost,
            ("client_id", LicenseClientId), ("redirect_uri", LicenseRedirect), ("response_type", "code id_token"),
            ("scope", "openid user"), ("state", State), ("nonce", Nonce), ("prompt", "none"));
        request.WithHeader("Authorization", "Bearer " + accessToken);

        using var response = await client.SendAsync(request);

        var location = ConsoleTestFlow.ParseRedirect(await ConsoleTestFlow.ReadRedirectAsync(response));

        // Клиенту лицензий параметры уходят во фрагмент, как поток входа в аккаунт у настоящего сервера.
        Assert.Matches("^[A-Za-z0-9_-]{43}$", location.Fragment["code"]);
        Assert.Equal(State, location.Fragment["state"]);
        Assert.Empty(location.Query);
        var identifier = ConsoleJwt.Payload(location.Fragment["id_token"]!);
        Assert.Equal(LicenseClientId, identifier.GetProperty("aud").GetString());
        Assert.Equal(Nonce, identifier.GetProperty("nonce").GetString());

        // Обмен кода возвращает токен доступа, к которому привязан идентификатор из адреса возврата.
        using var exchanged = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/connect/1.0.0/api/token", ConsoleServicesTestApp.AccountsHost,
            ("grant_type", "authorization_code"), ("code", location.Fragment["code"]), ("client_id", LicenseClientId), ("redirect_uri", LicenseRedirect)));
        var tokens = await ConsoleTestRequests.ReadJsonAsync(exchanged);
        Assert.Equal(HttpStatusCode.OK, exchanged.StatusCode);
        Assert.Equal(identifier.GetProperty("at_hash").GetString(),
            ConsoleJwt.Payload(tokens.GetProperty("id_token").GetString()!).GetProperty("at_hash").GetString());
    }

    // Вид адреса возврата назначен каждому клиенту до проверки на консоли: магазину и лицензиям фрагмент,
    // приложению Nintendo Switch Online строка запроса.
    [Theory]
    [InlineData(AccountSingleSignOnCallback.ShopClientId, "nintendo://shop.nx.sys", AccountRedirectForm.Fragment)]
    [InlineData(AccountSingleSignOnCallback.LicenseClientId, LicenseRedirect, AccountRedirectForm.Fragment)]
    [InlineData(AccountSingleSignOnCallback.NsoClientId, "nintendo://lhub.nx.sys", AccountRedirectForm.Query)]
    public async Task Authorize_CallbackForm_IsChosenPerClient(string clientId, string redirect, AccountRedirectForm form)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var browser = app.CreateBrowserClient();
        using var client = app.CreateClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var accessToken = await AccessTokenAsync(browser, client);
        var request = ConsoleTestRequests.Form(HttpMethod.Post, "/connect/1.0.0/authorize", ConsoleServicesTestApp.AccountsHost,
            ("client_id", clientId), ("redirect_uri", redirect), ("response_type", "code id_token"),
            ("scope", "openid"), ("state", State), ("nonce", Nonce), ("prompt", "none"));
        request.WithHeader("Authorization", "Bearer " + accessToken);

        using var response = await client.SendAsync(request);

        var location = ConsoleTestFlow.ParseRedirect(await ConsoleTestFlow.ReadRedirectAsync(response));
        var parameters = form == AccountRedirectForm.Fragment ? location.Fragment : location.Query;
        Assert.Equal(form == AccountRedirectForm.Fragment ? 0 : 4, location.Query.Count);
        Assert.Equal(form == AccountRedirectForm.Fragment ? 3 : 0, location.Fragment.Count);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", parameters["code"]);
        Assert.Equal(State, parameters["state"]);
        var identifier = ConsoleJwt.Payload(parameters["id_token"]!);
        Assert.Equal(clientId, identifier.GetProperty("aud").GetString());
        Assert.Equal(form == AccountRedirectForm.Query, parameters.ContainsKey("session_state"));
    }

    [Fact]
    public async Task Authorize_WithInvalidToken_Returns401()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(Request("form", "not-a-token"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(AccountOAuthError.InvalidToken, (await ConsoleTestRequests.ReadJsonAsync(response)).GetProperty("error").GetString());
    }

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("nintendo://e-license.nx.sys", "token")]
    public async Task Authorize_WithForeignRedirectOrResponseType_Returns400(string redirectUri, string responseType = "code")
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var browser = app.CreateBrowserClient();
        using var client = app.CreateClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var accessToken = await AccessTokenAsync(browser, client);
        var request = ConsoleTestRequests.Form(HttpMethod.Post, "/connect/1.0.0/authorize", ConsoleServicesTestApp.AccountsHost,
            ("client_id", LicenseClientId), ("redirect_uri", redirectUri), ("response_type", responseType));
        request.WithHeader("Authorization", "Bearer " + accessToken);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(AccountOAuthError.AccessDenied, (await ConsoleTestRequests.ReadJsonAsync(response)).GetProperty("error").GetString());
    }

    // Форма без токена доступа и без маркера защиты остаётся под защитой от подделки запроса.
    [Fact]
    public async Task Form_WithForgedBearerToken_IsNotTreatedAsSignIn()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var request = ConsoleTestRequests.Form(HttpMethod.Post, "/connect/1.0.0/authorize", ConsoleServicesTestApp.AccountsHost,
            ("action", "login"), ("nickname", "RunXPlayer"), ("password", ConsoleTestFlow.Password),
            ("client_id", LicenseClientId), ("redirect_uri", LicenseRedirect));
        request.WithHeader("Authorization", "Bearer forged-token-value");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static HttpRequestMessage Request(string variant, string accessToken) =>
        (variant switch
        {
            "form" => ConsoleTestRequests.Form(HttpMethod.Post, "/connect/1.0.0/authorize", ConsoleServicesTestApp.AccountsHost,
                ("client_id", LicenseClientId), ("redirect_uri", LicenseRedirect), ("state", State), ("scope", "openid nx")),
            "query" => ConsoleTestRequests.Empty(HttpMethod.Post,
                "/connect/1.0.0/authorize?client_id=" + LicenseClientId + "&redirect_uri=" + Uri.EscapeDataString(LicenseRedirect) + "&state=" + State,
                ConsoleServicesTestApp.AccountsHost),
            _ => ConsoleTestRequests.Json(HttpMethod.Post, "/connect/1.0.0/authorize",
                "{\"client_id\":\"" + LicenseClientId + "\",\"redirect_uri\":\"" + LicenseRedirect + "\",\"state\":\"" + State + "\"}",
                ConsoleServicesTestApp.AccountsHost),
        }).WithHeader("Authorization", "Bearer " + accessToken);

    // Токен доступа аккаунта RunX: как у консоли, получается входом на странице и обменом кода.
    private static async Task<string> AccessTokenAsync(HttpClient browser, HttpClient client)
    {
        var tokens = await ConsoleTestFlow.ExchangeCodeAsync(client, await ConsoleTestFlow.SignInOnPageAsync(browser, "RunXPlayer", ConsoleTestFlow.Password));
        return tokens.GetProperty("access_token").GetString()!;
    }
}
