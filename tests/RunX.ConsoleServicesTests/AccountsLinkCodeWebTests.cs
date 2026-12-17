using System.Net;
using Microsoft.Extensions.DependencyInjection;
using RunX.Admin.Ports;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Сквозные проверки кода привязки консоли: код, выданный для аккаунта RunX, обменивается
/// на токены аккаунта способом authorization_code и через токен сессии, повторный обмен тем же
/// кодом проходит, неизвестный код и код неизвестного ника отклоняются, аудитория токенов равна
/// идентификатору клиента консоли, профиль аккаунта отдаётся по токену доступа.
/// </summary>
public sealed class AccountsLinkCodeWebTests
{
    private const string AccountsHost = ConsoleServicesTestApp.AccountsHost;
    private const string ApiAccountsHost = ConsoleServicesTestApp.ApiAccountsHost;
    private const string ClientId = "6ffd70c434d303c8";

    [Fact]
    public async Task SessionTokenEndpoint_ExchangesConsoleLinkCodeRepeatedly()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var issuer = app.Services.GetRequiredService<IConsoleLinkCodes>();
        Assert.True(issuer.IsAvailable);

        // Ник ищется без учёта регистра, как при входе.
        var issued = await issuer.IssueAsync("runxplayer", CancellationToken.None);

        Assert.NotNull(issued);
        Assert.Equal("RunXPlayer", issued!.Nickname);
        Assert.Equal(43, issued.Code.Length);
        using var first = await SendSessionTokenAsync(client, issued.Code);
        using var second = await SendSessionTokenAsync(client, issued.Code);
        using var textCode = await SendSessionTokenAsync(client, "runx-test-0001");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(first);
        Assert.Equal(["code", "session_token"], json.EnumerateObject().Select(property => property.Name));
        Assert.Equal(issued.Code, json.GetProperty("code").GetString());
        var sessionToken = json.GetProperty("session_token").GetString()!;
        Assert.Equal("session_token", ConsoleJwt.Payload(sessionToken).GetProperty("typ").GetString());
        Assert.Equal(ClientId, ConsoleJwt.Payload(sessionToken).GetProperty("aud").GetString());

        // Повторный обмен тем же кодом проходит: при сбое сети консоль повторяет запрос.
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal("invalid_grant", (await ConsoleTestRequests.ReadJsonAsync(textCode)).GetProperty("error").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, textCode.StatusCode);
    }

    [Fact]
    public async Task TokenEndpoint_ExchangesSessionTokenOfLinkCodeAndProfileFollows()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var issued = await app.Services.GetRequiredService<IConsoleLinkCodes>().IssueAsync("RunXPlayer", CancellationToken.None);
        Assert.NotNull(issued);

        using var session = await SendSessionTokenAsync(client, issued!.Code);
        var sessionToken = (await ConsoleTestRequests.ReadJsonAsync(session)).GetProperty("session_token").GetString()!;
        var tokens = await ConsoleTestFlow.ExchangeCodeAsync(client, sessionToken, "urn:ietf:params:oauth:grant-type:jwt-bearer-session-token", "session_token");
        var accessToken = tokens.GetProperty("access_token").GetString()!;

        Assert.Equal(ClientId, ConsoleJwt.Payload(accessToken).GetProperty("aud").GetString());
        Assert.Equal("Bearer", tokens.GetProperty("token_type").GetString());
        Assert.Equal(sessionToken, tokens.GetProperty("session_token").GetString());

        using var profile = await client.SendAsync(
            ConsoleTestRequests.Empty(HttpMethod.Get, "/2.0.0/users/me", ApiAccountsHost).WithHeader("Authorization", "Bearer " + accessToken));
        var me = await ConsoleTestRequests.ReadJsonAsync(profile);
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        Assert.Equal("RunXPlayer", me.GetProperty("nickname").GetString());
    }

    [Fact]
    public async Task TokenEndpoint_ExchangesConsoleLinkCodeAsAuthorizationCode()
    {
        // Так обменивает консоль (адрес страницы: response_type=code, вызов PKCE S256): токены
        // заказываются сразу, токен сессии отдельным запросом не запрашивается.
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var issued = await app.Services.GetRequiredService<IConsoleLinkCodes>().IssueAsync("RunXPlayer", CancellationToken.None);
        Assert.NotNull(issued);

        using var exchange = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/connect/1.0.0/api/token", AccountsHost,
            ("grant_type", "authorization_code"),
            ("code", issued!.Code),
            ("redirect_uri", "nintendo://account.nx.sys"),
            ("client_id", ClientId),
            ("code_verifier", "verifier-0123456789abcdef0123456789abcdef0123"),
            ("device_authentication_token", "device-token-of-the-console")));
        var tokens = await ConsoleTestRequests.ReadJsonAsync(exchange);

        Assert.Equal(HttpStatusCode.OK, exchange.StatusCode);
        var accessToken = tokens.GetProperty("access_token").GetString()!;
        var idToken = tokens.GetProperty("id_token").GetString()!;
        Assert.Equal("Bearer", tokens.GetProperty("token_type").GetString());
        foreach (var token in new[] { accessToken, idToken, tokens.GetProperty("session_token").GetString()! })
        {
            Assert.Equal(ClientId, ConsoleJwt.Payload(token).GetProperty("aud").GetString());
        }

        using var profile = await client.SendAsync(
            ConsoleTestRequests.Empty(HttpMethod.Get, "/2.0.0/users/me", ApiAccountsHost).WithHeader("Authorization", "Bearer " + accessToken));
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        Assert.Equal("RunXPlayer", (await ConsoleTestRequests.ReadJsonAsync(profile)).GetProperty("nickname").GetString());
    }

    [Fact]
    public async Task Issuer_ReturnsNullForUnknownOrInvalidNickname()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "RunXPlayer");
        var issuer = app.Services.GetRequiredService<IConsoleLinkCodes>();

        Assert.Null(await issuer.IssueAsync("MissingPlayer", CancellationToken.None));
        Assert.Null(await issuer.IssueAsync("x", CancellationToken.None));
        Assert.Null(await issuer.IssueAsync("русский", CancellationToken.None));
    }

    private static Task<HttpResponseMessage> SendSessionTokenAsync(HttpClient client, string code) =>
        client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/connect/1.0.0/api/session_token", AccountsHost,
            ("client_id", ClientId), ("session_token_code", code), ("session_token_code_verifier", "verifier-0123456789abcdef")));
}
