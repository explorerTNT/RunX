using System.Net;
using System.Text.Json;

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
