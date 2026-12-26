using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RunX.Admin;
using RunX.AdminTests.Support;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.AdminTests;

/// <summary>
/// Публичный маршрут регистрации для страницы сайта: аккаунт создаётся через Identity с хешем
/// пароля и обязательным адресом электронной почты; каждый код ошибки приходит с русским текстом;
/// предварительный запрос допускается только с источника сайта; тело ограничено 4 КБ; не больше
/// пяти регистраций в минуту с адреса; маршрут отвечает только на имени сервера RunX. Пароль и
/// email не попадают ни в ответ, ни в журнал.
/// </summary>
public sealed class PublicRegisterTests
{
    private const string Email = "Player@Example.com";

    [Fact]
    public async Task Register_CreatesAccountWithHashedPasswordAndEmail()
    {
        await using var app = await PublicApiTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(PublicApiTestApp.Json(HttpMethod.Post, PublicApiTestApp.RegisterPath, Body("Player", PublicApiTestApp.Password, " " + Email + " ")));
        var json = await PublicApiTestApp.ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("no-store", Assert.Single(response.Headers.GetValues("Cache-Control")));
        Assert.Equal(["ok"], json.EnumerateObject().Select(property => property.Name));
        Assert.True(json.GetProperty("ok").GetBoolean());

        var account = await app.Identity.Accounts.FindByNicknameAsync("player", CancellationToken.None);
        Assert.NotNull(account);
        Assert.Equal("Player", account.Nickname.Display);
        Assert.Equal(Email, account.Email.Display);
        var credential = await app.Identity.Passwords.FindByAccountIdAsync(account.Id, CancellationToken.None);
        Assert.NotNull(credential);
        Assert.DoesNotContain(PublicApiTestApp.Password, credential.Hash.ToPhcString(), StringComparison.Ordinal);

        // Аккаунт виден панели и статусу: тот же путь регистрации, что у привязки из RunX Link.
        Assert.Equal(1, await app.Services.GetRequiredService<RunX.Admin.Ports.IAccountStore>().CountAsync(CancellationToken.None));
        var status = await PublicApiTestApp.ReadJsonAsync(await client.SendAsync(PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath)));
        Assert.Equal(1, status.GetProperty("accounts").GetInt32());
    }

    [Fact]
    public async Task Register_ReturnsEachErrorCodeWithRussianMessage()
    {
        await using var app = await PublicApiTestApp.StartAsync();
        using var client = app.CreateClient();

        // Четыре запроса: лимит регистраций с адреса равен пяти в минуту.
        var broken = await SendAsync(client, "{");
        var wrongTypes = await SendAsync(client, """{"nickname":5,"password":["a"],"email":"user@example.com"}""");
        var invalidNickname = await SendAsync(client, Body("ab", PublicApiTestApp.Password, Email));
        var weakPassword = await SendAsync(client, Body("Player", "short", Email));
        var missingEmail = await SendAsync(client, Body("Player", PublicApiTestApp.Password, ""));

        AssertError(broken, HttpStatusCode.BadRequest, PublicApiErrors.InvalidRequest, PublicApiErrors.InvalidRequestMessage);
        AssertError(wrongTypes, HttpStatusCode.BadRequest, PublicApiErrors.InvalidRequest, PublicApiErrors.InvalidRequestMessage);
        AssertError(invalidNickname, HttpStatusCode.BadRequest, PublicApiErrors.NicknameInvalid, PublicApiErrors.NicknameInvalidMessage);
        AssertError(weakPassword, HttpStatusCode.BadRequest, PublicApiErrors.WeakPassword, PublicApiErrors.WeakPasswordMessage);
        AssertError(missingEmail, HttpStatusCode.BadRequest, PublicApiErrors.EmailInvalid, PublicApiErrors.EmailInvalidMessage);

        // Ни одна неудачная попытка не создала аккаунт.
        Assert.Empty(await app.Identity.Accounts.ListAsync(0, 10, CancellationToken.None));
    }

    [Fact]
    public async Task Register_TakenNickname_IsRejectedIgnoringCase()
    {
        await using var app = await PublicApiTestApp.StartAsync();
        using var client = app.CreateClient();
        await app.AddAccountAsync("Player");

        using var response = await client.SendAsync(PublicApiTestApp.Json(HttpMethod.Post, PublicApiTestApp.RegisterPath, Body("PLAYER", PublicApiTestApp.Password, Email)));

        AssertError(response, HttpStatusCode.BadRequest, PublicApiErrors.NicknameTaken, PublicApiErrors.NicknameTakenMessage);
        Assert.Single(await app.Identity.Accounts.ListAsync(0, 10, CancellationToken.None));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("Name <user@example.com>")]
    [InlineData("   ")]
    public async Task Register_WithInvalidEmail_IsRejected(string email)
    {
        await using var app = await PublicApiTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(PublicApiTestApp.Json(HttpMethod.Post, PublicApiTestApp.RegisterPath, Body("Player", PublicApiTestApp.Password, email)));

        AssertError(response, HttpStatusCode.BadRequest, PublicApiErrors.EmailInvalid, PublicApiErrors.EmailInvalidMessage);
        Assert.Empty(await app.Identity.Accounts.ListAsync(0, 10, CancellationToken.None));
    }

    [Fact]
    public async Task Register_WithoutEmailField_IsRejected()
    {
        await using var app = await PublicApiTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(PublicApiTestApp.Json(HttpMethod.Post, PublicApiTestApp.RegisterPath, """{"nickname":"Player","password":"correct-horse-battery"}"""));

        AssertError(response, HttpStatusCode.BadRequest, PublicApiErrors.EmailInvalid, PublicApiErrors.EmailInvalidMessage);
        Assert.Empty(await app.Identity.Accounts.ListAsync(0, 10, CancellationToken.None));
    }

    [Fact]
    public async Task Register_BeyondLimit_Gets429_AndStatusKeepsItsOwnLimit()
    {
        await using var app = await PublicApiTestApp.StartAsync();
        using var client = app.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var attempt = 1; attempt <= 6; attempt++)
        {
            using var response = await client.SendAsync(PublicApiTestApp.Json(
                HttpMethod.Post, PublicApiTestApp.RegisterPath, Body("Player" + attempt, PublicApiTestApp.Password, "player" + attempt + "@example.com")));
            statuses.Add(response.StatusCode);
        }

        Assert.Equal(
            [HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.TooManyRequests],
            statuses);
        using var rejected = await client.SendAsync(PublicApiTestApp.Json(HttpMethod.Post, PublicApiTestApp.RegisterPath, Body("Seventh", PublicApiTestApp.Password, Email)));
        var json = await PublicApiTestApp.ReadJsonAsync(rejected);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal(PublicApiErrors.RateLimited, json.GetProperty("error").GetString());
        Assert.Equal(PublicApiErrors.RateLimitedMessage, json.GetProperty("message").GetString());
        Assert.Equal(5, (await app.Identity.Accounts.ListAsync(0, 10, CancellationToken.None)).Count);

        // Лимит регистраций не расходует лимит статуса: у маршрутов разные окна.
        using var status = await client.SendAsync(PublicApiTestApp.Request(HttpMethod.Get, PublicApiTestApp.StatusPath));
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
    }

    [Fact]
    public async Task Register_Preflight_IsAllowedOnlyFromSiteOrigin()
    {
        await using var app = await PublicApiTestApp.StartAsync();
        using var client = app.CreateClient();

        using var allowed = await client.SendAsync(Preflight(PublicApiTestApp.SiteOrigin));
        using var foreign = await client.SendAsync(Preflight("https://foreign.example.test"));

        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
        Assert.Equal(PublicApiTestApp.SiteOrigin, Assert.Single(allowed.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Contains("POST", Assert.Single(allowed.Headers.GetValues("Access-Control-Allow-Methods")), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Content-Type", Assert.Single(allowed.Headers.GetValues("Access-Control-Allow-Headers")), StringComparison.OrdinalIgnoreCase);
        Assert.False(allowed.Headers.Contains("Access-Control-Allow-Credentials"));
        Assert.Equal(HttpStatusCode.NoContent, foreign.StatusCode);
        Assert.False(foreign.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Register_OversizedBody_IsRejectedBeforeReading()
    {
        await using var app = await PublicApiTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(PublicApiTestApp.Json(
            HttpMethod.Post, PublicApiTestApp.RegisterPath, Body("Player", PublicApiTestApp.Password, "user@" + new string('a', 5000) + ".example.com")));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Empty(await app.Identity.Accounts.ListAsync(0, 10, CancellationToken.None));
    }

    [Fact]
    public async Task Register_AnswersOnlyOnRunXHostName()
    {
        await using var app = await PublicApiTestApp.StartAsync();
        using var client = app.CreateClient();

        using var nintendo = await client.SendAsync(PublicApiTestApp.Json(HttpMethod.Post, PublicApiTestApp.RegisterPath, Body("Player", PublicApiTestApp.Password, Email), PublicApiTestApp.NintendoHost));

        // На чужом имени маршрут не существует: 404, аккаунт не создан.
        Assert.Equal(HttpStatusCode.NotFound, nintendo.StatusCode);
        Assert.Empty(await app.Identity.Accounts.ListAsync(0, 10, CancellationToken.None));
    }

    [Fact]
    public async Task Register_LogsResultOnly_NeverPasswordNicknameOrEmail()
    {
        var logs = new CapturingLoggerProvider();
        await using var app = await PublicApiTestApp.StartAsync(logs: logs);
        using var client = app.CreateClient();
        const string email = "secret-mail-7c1f@example.com";
        const string password = "secret-passphrase-9";

        using var granted = await client.SendAsync(PublicApiTestApp.Json(HttpMethod.Post, PublicApiTestApp.RegisterPath, Body("LogPlayer", password, email)));
        using var denied = await client.SendAsync(PublicApiTestApp.Json(HttpMethod.Post, PublicApiTestApp.RegisterPath, Body("LogPlayer", password, email)));
        await denied.Content.ReadAsStringAsync();

        var results = logs.Records
            .Where(record => record.Category == PublicRegisterEndpoint.LogCategory)
            .Select(record => record.Message)
            .ToArray();

        Assert.Equal(
            ["Публичная регистрация аккаунта RunX: ok", "Публичная регистрация аккаунта RunX: nickname_taken"],
            results);
        Assert.DoesNotContain(logs.Records, record => record.Message.Contains(password, StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Records, record => record.Message.Contains(email, StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Records, record => record.Message.Contains("LogPlayer", StringComparison.Ordinal));
        Assert.DoesNotContain(password, await granted.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.DoesNotContain(email, await denied.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    private static string Body(string nickname, string password, string email) =>
        JsonSerializer.Serialize(new PublicRegisterRequest(nickname, password, email));

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string json)
    {
        using var request = PublicApiTestApp.Json(HttpMethod.Post, PublicApiTestApp.RegisterPath, json);
        return await client.SendAsync(request);
    }

    private static HttpRequestMessage Preflight(string origin) =>
        PublicApiTestApp.Header(PublicApiTestApp.Header(PublicApiTestApp.Header(
                PublicApiTestApp.Request(HttpMethod.Options, PublicApiTestApp.RegisterPath),
                "Origin", origin),
            "Access-Control-Request-Method", "POST"),
        "Access-Control-Request-Headers", "content-type");

    private static void AssertError(HttpResponseMessage response, HttpStatusCode status, string error, string message)
    {
        Assert.Equal(status, response.StatusCode);
        var json = PublicApiTestApp.ReadJsonAsync(response).GetAwaiter().GetResult();
        Assert.Equal(["ok", "error", "message"], json.EnumerateObject().Select(property => property.Name));
        Assert.False(json.GetProperty("ok").GetBoolean());
        Assert.Equal(error, json.GetProperty("error").GetString());
        Assert.Equal(message, json.GetProperty("message").GetString());
    }
}
