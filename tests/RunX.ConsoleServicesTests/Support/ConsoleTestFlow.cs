using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RunX.Identity.Domain;

namespace RunX.ConsoleServicesTests.Support;

/// <summary>
/// Общие шаги протокола для сквозных проверок: запрос вызова и чтение набора ключей.
/// Идентификаторы в тестах синтетические.
/// </summary>
internal static class ConsoleTestFlow
{
    /// <summary>Синтетический идентификатор клиента dauth.</summary>
    public const string ClientId = "0123456789abcdef";

    /// <summary>Второй синтетический идентификатор клиента dauth.</summary>
    public const string SecondClientId = "fedcba9876543210";

    /// <summary>Синтетический идентификатор приложения aauth.</summary>
    public const string ApplicationId = "0100abcdef012345";

    /// <summary>Синтетическая версия приложения aauth.</summary>
    public const string ApplicationVersion = "00010000";

    /// <summary>Синтетический код состояния запроса авторизации.</summary>
    public const string State = "state-0123456789abcdef";

    /// <summary>Синтетический nonce запроса авторизации.</summary>
    public const string Nonce = "nonce-fedcba9876543210";

    /// <summary>Синтетический адрес возврата консоли.</summary>
    public const string RedirectUri = "nintendo://account.nx.sys";

    /// <summary>Синтетический пароль аккаунта RunX в тестах.</summary>
    public const string Password = "correct-horse-battery";

    /// <summary>Адрес страницы входа с параметрами запроса авторизации консоли.</summary>
    public static string AuthorizeUri(string responseType = "code") =>
        $"/connect/1.0.0/authorize?client_id=6ffd70c434d303c8&redirect_uri={Uri.EscapeDataString(RedirectUri)}"
        + $"&response_type={responseType}&scope=nx&state={State}&nonce={Nonce}&theme=login_form";

    /// <summary>Запрашивает анонимный токен BaaS и возвращает его.</summary>
    public static async Task<string> RequestBaasTokenAsync(HttpClient client, string host = ConsoleServicesTestApp.BaasHost)
    {
        ArgumentNullException.ThrowIfNull(client);

        using var response = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/1.0.0/application/token", host, ("grantType", "public_client"), ("assertion", "header.payload.signature")));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await ConsoleTestRequests.ReadJsonAsync(response)).GetProperty("accessToken").GetString()!;
    }

    /// <summary>Создаёт пользователя консоли с аккаунтом устройства и возвращает тело ответа.</summary>
    public static async Task<JsonElement> CreateBaasUserAsync(HttpClient client, string host = ConsoleServicesTestApp.BaasHost)
    {
        ArgumentNullException.ThrowIfNull(client);

        var request = ConsoleTestRequests.Empty(HttpMethod.Post, "/1.0.0/users", host);
        request.WithHeader("Authorization", "Bearer " + await RequestBaasTokenAsync(client, host));
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ConsoleTestRequests.ReadJsonAsync(response);
    }

    /// <summary>Регистрирует аккаунт RunX через Identity, как это сделала бы форма регистрации.</summary>
    public static async Task RegisterRunXAccountAsync(ConsoleServicesTestApp app, string nickname, string password = Password)
    {
        ArgumentNullException.ThrowIfNull(app);
        var registration = app.Services.GetRequiredService<RegistrationService>();
        var result = await registration.RegisterAsync(nickname, password, CancellationToken.None);
        Assert.True(result.IsSuccess, $"Регистрация аккаунта RunX не прошла: {result.Error}.");
    }

    /// <summary>
    /// Проходит страницу входа как браузер консоли: читает страницу, отправляет форму входа
    /// с маркером защиты и возвращает код авторизации из адреса возврата.
    /// </summary>
    public static async Task<string> SignInOnPageAsync(HttpClient browser, string nickname, string password)
    {
        ArgumentNullException.ThrowIfNull(browser);
        var page = await browser.GetStringAsync(AuthorizeUri());
        using var response = await browser.PostAsync(
            "/connect/1.0.0/authorize",
            ConsoleTestRequests.FormContent(
                (ConsoleServicesTestApp.AntiforgeryField, ConsoleTestRequests.ReadAntiforgeryToken(page)),
                ("action", "login"),
                ("nickname", nickname),
                ("password", password),
                ("client_id", "6ffd70c434d303c8"),
                ("redirect_uri", RedirectUri),
                ("response_type", "code"),
                ("scope", "nx"),
                ("state", State),
                ("nonce", Nonce)));
        var location = ParseRedirect(await ReadRedirectAsync(response));
        return location.Query["code"]!;
    }

    /// <summary>Обменивает код авторизации на токены и возвращает тело ответа.</summary>
    public static async Task<JsonElement> ExchangeCodeAsync(HttpClient client, string code, string grantType = "authorization_code", string? credentialName = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        using var response = await client.SendAsync(ConsoleTestRequests.Form(
            HttpMethod.Post, "/connect/1.0.0/api/token", ConsoleServicesTestApp.AccountsHost,
            ("grant_type", grantType), (credentialName ?? "code", code), ("client_id", "6ffd70c434d303c8"), ("redirect_uri", RedirectUri)));
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return json;
    }

    /// <summary>
    /// Читает заголовок Location из ответа 302 в том виде, в каком он ушёл с сервера:
    /// разбор заголовка клиентом нормализует незнакомую схему nintendo.
    /// </summary>
    public static async Task<string> ReadRedirectAsync(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var body = await ConsoleTestRequests.BodyAsync(response);
        Assert.True(response.StatusCode == HttpStatusCode.Redirect, $"Ожидался redirect, получен {response.StatusCode}: {body}");
        Assert.True(response.Headers.NonValidated.Contains("Location"), "В ответе нет адреса возврата.");
        return response.Headers.NonValidated["Location"].ToString();
    }

    /// <summary>Разбирает адрес возврата: схема, адрес, параметры строки запроса и фрагмента.</summary>
    public static (string Scheme, string Authority, Dictionary<string, string> Query, Dictionary<string, string> Fragment) ParseRedirect(string location)
    {
        ArgumentNullException.ThrowIfNull(location);
        var fragmentIndex = location.IndexOf('#');
        var withoutFragment = fragmentIndex >= 0 ? location[..fragmentIndex] : location;
        var fragment = fragmentIndex >= 0 ? location[(fragmentIndex + 1)..] : string.Empty;
        var queryIndex = withoutFragment.IndexOf('?');
        var prefix = queryIndex >= 0 ? withoutFragment[..queryIndex] : withoutFragment;
        var query = queryIndex >= 0 ? withoutFragment[(queryIndex + 1)..] : string.Empty;
        var schemeEnd = prefix.IndexOf("://", StringComparison.Ordinal);
        Assert.True(schemeEnd > 0, "В адресе возврата нет схемы.");
        return (prefix[..schemeEnd], prefix[(schemeEnd + 3)..], ParseQuery(query), ParseQuery(fragment));
    }

    /// <summary>Разбирает строку запроса в словарь.</summary>
    public static Dictionary<string, string> ParseQuery(string query) =>
        query.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair.Length > 1 ? pair[1] : string.Empty), StringComparer.Ordinal);

    /// <summary>Читает набор ключей с сервера и возвращает его JSON.</summary>
    public static async Task<JsonElement> GetCertificatesAsync(HttpClient client, string path, string host)
    {
        ArgumentNullException.ThrowIfNull(client);

        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, path, host));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ConsoleTestRequests.ReadJsonAsync(response);
    }

    /// <summary>Запрашивает вызов dauth и возвращает закодированное значение вызова.</summary>
    public static async Task<string> RequestChallengeAsync(HttpClient client, string version = "v8")
    {
        ArgumentNullException.ThrowIfNull(client);

        using var response = await client.SendAsync(
            ConsoleTestRequests.Json(HttpMethod.Post, $"/{version}/challenge", "{\"key_generation\":21}", ConsoleServicesTestApp.DauthHost));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var challenge = (await ConsoleTestRequests.ReadJsonAsync(response)).GetProperty("challenge").GetString();
        return challenge ?? throw new InvalidOperationException("В ответе нет вызова.");
    }

    /// <summary>Читает набор ключей и возвращает его JSON.</summary>
    public static async Task<JsonElement> GetKeysAsync(HttpClient client, string host = ConsoleServicesTestApp.DcertHost)
    {
        ArgumentNullException.ThrowIfNull(client);

        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/keys", host));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ConsoleTestRequests.ReadJsonAsync(response);
    }
}
