using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Проверки маршрута привязки для домашней программы RunX Link: регистрация и вход выдают код,
/// который консоль обменивает на токены; неверный пароль и неизвестный ник дают одно сообщение;
/// несовпавшие пароли и неполный запрос отклоняются; в ответе нет пароля.
/// </summary>
public sealed class ConsoleLinkWebTests
{
    private const string LinkPath = "/runx/console-link";
    private const string Password = "Correct-Horse-42!";
    private const string WrongPassword = "Wrong-Horse-42!";

    [Fact]
    public async Task Register_ReturnsLinkCodeThatExchangesForTokens()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await SendAsync(client, "register", "LinkPlayer", Password, Password);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("LinkPlayer", json.GetProperty("nickname").GetString());
        var code = json.GetProperty("code").GetString()!;
        Assert.Matches("^[A-Za-z0-9_-]{43}$", code);
        var tokens = await ConsoleTestFlow.ExchangeCodeAsync(client, code);
        var accessToken = tokens.GetProperty("access_token").GetString()!;
        Assert.Equal(AccountLinkCodeService.ConsoleClientId, ConsoleJwt.Payload(accessToken).GetProperty("aud").GetString());
    }

    [Fact]
    public async Task SignIn_FindsNicknameInAnyCase()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "LinkPlayer", Password);

        using var response = await SendAsync(client, "login", "linkplayer", Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal("LinkPlayer", json.GetProperty("nickname").GetString());
        Assert.Matches("^[A-Za-z0-9_-]{43}$", json.GetProperty("code").GetString()!);
    }

    [Fact]
    public async Task SignIn_WithWrongPasswordOrUnknownNickname_ReturnsSameMessage()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        await ConsoleTestFlow.RegisterRunXAccountAsync(app, "LinkPlayer", Password);

        using var wrongPassword = await SendAsync(client, "login", "LinkPlayer", WrongPassword);
        using var unknownNickname = await SendAsync(client, "login", "NobodyHere", WrongPassword);

        Assert.Equal(HttpStatusCode.BadRequest, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknownNickname.StatusCode);
        Assert.Equal(AccountAuthorizationService.InvalidCredentialsMessage, (await ConsoleTestRequests.ReadJsonAsync(wrongPassword)).GetProperty("error").GetString());
        Assert.Equal(AccountAuthorizationService.InvalidCredentialsMessage, (await ConsoleTestRequests.ReadJsonAsync(unknownNickname)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task Register_WithMismatchedRepeat_ReturnsErrorAndNoAccount()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await SendAsync(client, "register", "LinkPlayer", Password, WrongPassword);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Пароли не совпадают.", json.GetProperty("error").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("code").ValueKind);
    }

    [Fact]
    public async Task IncompleteRequest_Returns400()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var noPassword = await SendAsync(client, "login", "LinkPlayer", "");
        using var unknownIntent = await SendAsync(client, "restore", "LinkPlayer", Password);

        Assert.Equal(HttpStatusCode.BadRequest, noPassword.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknownIntent.StatusCode);
        Assert.Equal(ConsoleLinkService.FailedMessage, (await ConsoleTestRequests.ReadJsonAsync(unknownIntent)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task Reply_NeverContainsPassword()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var granted = await SendAsync(client, "register", "LinkPlayer", Password, Password);
        using var denied = await SendAsync(client, "login", "LinkPlayer", WrongPassword);

        Assert.DoesNotContain(Password, await granted.Content.ReadAsStringAsync());
        Assert.DoesNotContain(WrongPassword, await denied.Content.ReadAsStringAsync());
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string intent, string nickname, string password, string? repeat = null) =>
        client.SendAsync(ConsoleTestRequests.Json(
            HttpMethod.Post,
            LinkPath,
            $$"""{"intent":"{{intent}}","nickname":"{{nickname}}","password":"{{password}}","passwordRepeat":"{{repeat}}"}"""));
}
