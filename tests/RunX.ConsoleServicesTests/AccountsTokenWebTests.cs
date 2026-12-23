using System.Net;
using System.Text.Json;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Сквозные проверки обмена токенов и профиля сервера аккаунтов: код с страницы входа
/// обменивается на токены один раз, повторный обмен получает 400, токен сессии
/// обменивается многократно, чужой токен обновления отклоняется, профиль отдаётся
/// по токену доступа, набор ключей издателя выложен на своём имени.
/// </summary>
public sealed class AccountsTokenWebTests
{
    private const string AccountsHost = ConsoleServicesTestApp.AccountsHost;
    private const string ApiAccountsHost = ConsoleServicesTestApp.ApiAccountsHost;

    [Fact]
    public async Task SessionTokenEndpoint_ReturnsSessionTokenWithoutConsumingCode()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var browser = app.CreateBrowserClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var code = await ConsoleTestFlow.SignInOnPageAsync(browser, "RunXPlayer", ConsoleTestFlow.Password);

        using var first = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/connect/1.0.0/api/session_token", AccountsHost,
            ("client_id", "6ffd70c434d303c8"), ("session_token_code", code), ("session_token_code_verifier", ConsoleTestFlow.State)));
        using var second = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/connect/1.0.0/api/session_token", AccountsHost,
            ("client_id", "6ffd70c434d303c8"), ("session_token_code", code)));
        using var unknown = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/connect/1.0.0/api/session_token", AccountsHost, ("client_id", "6ffd70c434d303c8"), ("session_token_code", "AAAA")));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(first);
        Assert.Equal(["code", "session_token"], json.EnumerateObject().Select(property => property.Name));
        Assert.Equal(code, json.GetProperty("code").GetString());
        var sessionToken = json.GetProperty("session_token").GetString()!;
        Assert.Equal(sessionToken, (await ConsoleTestRequests.ReadJsonAsync(second)).GetProperty("session_token").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal("invalid_grant", (await ConsoleTestRequests.ReadJsonAsync(unknown)).GetProperty("error").GetString());

        // Код не израсходован: обмен на токены проходит.
        var tokens = await ConsoleTestFlow.ExchangeCodeAsync(client, code);
        Assert.Equal(sessionToken, tokens.GetProperty("session_token").GetString());
    }

    [Fact]
    public async Task TokenEndpoint_ExchangesCodeOnce()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var browser = app.CreateBrowserClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var jwks = await ConsoleTestFlow.GetCertificatesAsync(client, "/1.0.0/certificates", AccountsHost);
        var code = await ConsoleTestFlow.SignInOnPageAsync(browser, "RunXPlayer", ConsoleTestFlow.Password);

        using var first = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/connect/1.0.0/api/token", AccountsHost,
            ("grant_type", "authorization_code"), ("code", code), ("redirect_uri", ConsoleTestFlow.RedirectUri), ("client_id", "6ffd70c434d303c8")));
        using var second = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/connect/1.0.0/api/token", AccountsHost,
            ("grant_type", "authorization_code"), ("code", code), ("redirect_uri", ConsoleTestFlow.RedirectUri), ("client_id", "6ffd70c434d303c8")));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(first);
        Assert.Equal(
            ["access_token", "token_type", "expires_in", "id_token", "refresh_token", "session_token", "scope"],
            json.EnumerateObject().Select(property => property.Name));
        Assert.Equal("Bearer", json.GetProperty("token_type").GetString());
        Assert.Equal(900, json.GetProperty("expires_in").GetInt64());
        // Права списком строк, как у настоящего ответа сервера аккаунтов.
        Assert.Equal(["nx"], json.GetProperty("scope").EnumerateArray().Select(item => item.GetString()));

        var accessToken = json.GetProperty("access_token").GetString()!;
        var idToken = json.GetProperty("id_token").GetString()!;
        ConsoleJwt.VerifySignature(accessToken, jwks);
        ConsoleJwt.VerifySignature(idToken, jwks);
        Assert.Equal("https://accounts.nintendo.com/1.0.0/certificates", ConsoleJwt.Header(accessToken).GetProperty("jku").GetString());
        Assert.Equal(AccountTokenIssuer.Issuer, ConsoleJwt.Payload(accessToken).GetProperty("iss").GetString());
        Assert.Equal(ConsoleTestFlow.Nonce, ConsoleJwt.Payload(idToken).GetProperty("nonce").GetString());
        Assert.Equal("id_token", ConsoleJwt.Payload(idToken).GetProperty("typ").GetString());
        Assert.Equal(ConsoleProfile.Country, ConsoleJwt.Payload(idToken).GetProperty("country").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Equal("{\"error\":\"invalid_grant\",\"error_description\":\"" + AccountOAuthError.Grant().Description + "\"}", await ConsoleTestRequests.BodyAsync(second));
    }

    [Fact]
    public async Task TokenEndpoint_ExchangesRefreshAndSessionTokensRepeatedly()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var browser = app.CreateBrowserClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var tokens = await ConsoleTestFlow.ExchangeCodeAsync(client, await ConsoleTestFlow.SignInOnPageAsync(browser, "RunXPlayer", ConsoleTestFlow.Password));
        var refresh = tokens.GetProperty("refresh_token").GetString()!;
        var session = tokens.GetProperty("session_token").GetString()!;

        var byRefresh = await ConsoleTestFlow.ExchangeCodeAsync(client, refresh, "refresh_token", "refresh_token");
        var byRefreshAgain = await ConsoleTestFlow.ExchangeCodeAsync(client, refresh, "refresh_token", "refresh_token");
        var bySession = await ConsoleTestFlow.ExchangeCodeAsync(client, session, "urn:ietf:params:oauth:grant-type:jwt-bearer-session-token", "session_token");

        Assert.Equal(refresh, byRefresh.GetProperty("refresh_token").GetString());
        Assert.NotEqual(tokens.GetProperty("access_token").GetString(), byRefresh.GetProperty("access_token").GetString());
        Assert.Equal(refresh, byRefreshAgain.GetProperty("refresh_token").GetString());
        Assert.Equal(session, bySession.GetProperty("session_token").GetString());
        Assert.Equal(["nx"], bySession.GetProperty("scope").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public async Task TokenEndpoint_RejectsForeignAndMalformedRequests()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        const string path = "/connect/1.0.0/api/token";

        using var foreignRefresh = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, path, AccountsHost, ("grant_type", "refresh_token"), ("refresh_token", "nintendo-refresh-token")));
        using var foreignSession = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, path, AccountsHost, ("grant_type", "urn:ietf:params:oauth:grant-type:jwt-bearer-session-token"), ("session_token", "nintendo-session-token")));
        using var unknownCode = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, path, AccountsHost, ("grant_type", "authorization_code"), ("code", "AAAA"), ("redirect_uri", ConsoleTestFlow.RedirectUri)));
        using var unsupported = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, path, AccountsHost, ("grant_type", "password"), ("username", "u"), ("password", "p")));
        using var noGrant = await client.SendAsync(ConsoleTestRequests.Form(HttpMethod.Post, path, AccountsHost, ("code", "x")));
        using var notForm = await client.SendAsync(ConsoleTestRequests.Json(HttpMethod.Post, path, "{\"grant_type\":\"refresh_token\"}", AccountsHost));

        Assert.Equal(HttpStatusCode.BadRequest, foreignRefresh.StatusCode);
        Assert.Equal("invalid_grant", (await ConsoleTestRequests.ReadJsonAsync(foreignRefresh)).GetProperty("error").GetString());
        Assert.Equal("invalid_grant", (await ConsoleTestRequests.ReadJsonAsync(foreignSession)).GetProperty("error").GetString());
        Assert.Equal("invalid_grant", (await ConsoleTestRequests.ReadJsonAsync(unknownCode)).GetProperty("error").GetString());
        Assert.Equal("unsupported_grant_type", (await ConsoleTestRequests.ReadJsonAsync(unsupported)).GetProperty("error").GetString());
        Assert.Equal("invalid_request", (await ConsoleTestRequests.ReadJsonAsync(noGrant)).GetProperty("error").GetString());
        Assert.Equal("invalid_request", (await ConsoleTestRequests.ReadJsonAsync(notForm)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task UsersMe_ReturnsProfileOfRunXAccount()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var browser = app.CreateBrowserClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var tokens = await ConsoleTestFlow.ExchangeCodeAsync(client, await ConsoleTestFlow.SignInOnPageAsync(browser, "RunXPlayer", ConsoleTestFlow.Password));
        var accessToken = tokens.GetProperty("access_token").GetString()!;

        using var response = await client.SendAsync(
            ConsoleTestRequests.Empty(HttpMethod.Get, "/2.0.0/users/me", ApiAccountsHost).WithHeader("Authorization", "Bearer " + accessToken));
        using var byId = await client.SendAsync(
            ConsoleTestRequests.Empty(
                HttpMethod.Get, "/2.0.0/users/" + ConsoleJwt.Payload(accessToken).GetProperty("sub").GetString(), ApiAccountsHost)
                .WithHeader("Authorization", "Bearer " + accessToken));
        using var otherId = await client.SendAsync(
            ConsoleTestRequests.Empty(HttpMethod.Get, "/2.0.0/users/0000000000000000", ApiAccountsHost).WithHeader("Authorization", "Bearer " + accessToken));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal("RunXPlayer", profile.GetProperty("nickname").GetString());
        Assert.Equal(ConsoleJwt.Payload(accessToken).GetProperty("sub").GetString(), profile.GetProperty("id").GetString());
        Assert.Equal(ConsoleProfile.Country, profile.GetProperty("country").GetString());
        Assert.Equal(ConsoleProfile.Birthday, profile.GetProperty("birthday").GetString());
        Assert.True(profile.GetProperty("agreedTerms").GetProperty("EULA").GetBoolean());
        // Поля времени изменения и вложенные записи согласий, как у настоящего ответа.
        Assert.Equal(0, profile.GetProperty("emailOptedInUpdatedAt").GetInt64());
        Assert.Equal(0, profile.GetProperty("clientFriendsOptedInUpdatedAt").GetInt64());
        Assert.Equal(0, profile.GetProperty("analyticsOptedInUpdatedAt").GetInt64());
        Assert.False(profile.GetProperty("eachEmailOptedIn").GetProperty("survey").GetProperty("optedIn").GetBoolean());
        Assert.False(profile.GetProperty("eachEmailOptedIn").GetProperty("deals").GetProperty("optedIn").GetBoolean());
        Assert.False(profile.GetProperty("analyticsPermissions").GetProperty("internalAnalysis").GetProperty("permitted").GetBoolean());
        Assert.False(profile.GetProperty("analyticsPermissions").GetProperty("targetMarketing").GetProperty("permitted").GetBoolean());
        // Решение владельца проекта от 23 декабря 2026: каждый аккаунт RunX считается с действующей подпиской.
        Assert.True(profile.GetProperty("summary").GetProperty("nintendo").GetProperty("hasMembership").GetBoolean());
        Assert.False(profile.GetProperty("termsAgreementRequired").GetBoolean());
        Assert.False(profile.GetProperty("isChild").GetBoolean());
        // Почты у аккаунта RunX нет: поле пустое, идентификатор входа и регион отсутствуют.
        Assert.Equal(string.Empty, profile.GetProperty("email").GetString());
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("loginId").ValueKind);
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("region").ValueKind);

        Assert.Equal(HttpStatusCode.OK, byId.StatusCode);
        Assert.Equal(profile.GetRawText(), (await ConsoleTestRequests.ReadJsonAsync(byId)).GetRawText());
        Assert.Equal(HttpStatusCode.Unauthorized, otherId.StatusCode);
    }

    [Fact]
    public async Task UsersMe_WithoutValidToken_Returns401()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var none = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/2.0.0/users/me", ApiAccountsHost));
        using var foreign = await client.SendAsync(
            ConsoleTestRequests.Empty(HttpMethod.Get, "/2.0.0/users/me", ApiAccountsHost).WithHeader("Authorization", "Bearer header.payload.signature"));

        Assert.Equal(HttpStatusCode.Unauthorized, none.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, foreign.StatusCode);
        Assert.Equal("{\"error\":\"invalid_token\",\"error_description\":\"" + AccountOAuthError.Token().Description + "\"}", await ConsoleTestRequests.BodyAsync(foreign));
    }

    [Fact]
    public async Task Certificates_AreBoundToAccountsHost()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        var jwks = await ConsoleTestFlow.GetCertificatesAsync(client, "/1.0.0/certificates", AccountsHost);
        using var baas = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/1.0.0/certificates", ConsoleServicesTestApp.BaasHost));
        using var apiHost = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/1.0.0/certificates", ApiAccountsHost));

        var kid = Assert.Single(jwks.GetProperty("keys").EnumerateArray()).GetProperty("kid").GetString();
        Assert.NotEqual(kid, Assert.Single((await ConsoleTestRequests.ReadJsonAsync(baas)).GetProperty("keys").EnumerateArray()).GetProperty("kid").GetString());
        Assert.Equal(HttpStatusCode.NotFound, apiHost.StatusCode);
    }
}
