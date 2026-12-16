using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace RunX.ConsoleServicesTests.Support;

/// <summary>
/// Запросы консоли и разбор ответов. Заголовок Host задаётся явно: у имени Nintendo
/// маршруты те же, что у любого другого имени, кроме наборов ключей издателей.
/// </summary>
internal static partial class ConsoleTestRequests
{
    /// <summary>Извлекает значение скрытого поля маркера защиты от подделки запроса из HTML страницы.</summary>
    public static string ReadAntiforgeryToken(string html)
    {
        ArgumentNullException.ThrowIfNull(html);
        var match = AntiforgeryPattern().Match(html);
        return match.Success ? match.Groups[1].Value : throw new InvalidOperationException("На странице нет маркера защиты от подделки запроса.");
    }

    /// <summary>Содержимое формы для отправки из пар имя-значение.</summary>
    public static FormUrlEncodedContent FormContent(params (string Key, string Value)[] fields) =>
        new(fields.Select(field => new KeyValuePair<string, string>(field.Key, field.Value)));

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex AntiforgeryPattern();
    /// <summary>Запрос с телом JSON.</summary>
    public static HttpRequestMessage Json(HttpMethod method, string path, string json, string? host = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        request.Headers.Host = host;
        return request;
    }

    /// <summary>Запрос с телом формы.</summary>
    public static HttpRequestMessage Form(HttpMethod method, string path, string? host, params (string Key, string Value)[] fields)
    {
        var content = new FormUrlEncodedContent(fields.Select(field => new KeyValuePair<string, string>(field.Key, field.Value)));
        var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.Host = host;
        return request;
    }

    /// <summary>Запрос без тела.</summary>
    public static HttpRequestMessage Empty(HttpMethod method, string path, string? host = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Host = host;
        return request;
    }

    /// <summary>Заменяет тип содержимого тела и возвращает тот же запрос.</summary>
    public static HttpRequestMessage WithContentType(this HttpRequestMessage request, string contentType)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Content!.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        return request;
    }

    /// <summary>Добавляет заголовок запроса и возвращает тот же запрос.</summary>
    public static HttpRequestMessage WithHeader(this HttpRequestMessage request, string name, string value)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Headers.Add(name, value);
        return request;
    }

    /// <summary>Читает тело ответа как JSON.</summary>
    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    /// <summary>Читает тело ответа как строку.</summary>
    public static async Task<string> BodyAsync(HttpResponseMessage response) =>
        response.Content is null ? string.Empty : await response.Content.ReadAsStringAsync();

    /// <summary>Читает тело ответа как строки без пустых.</summary>
    public static async Task<string[]> LinesAsync(HttpResponseMessage response) =>
        (await BodyAsync(response)).Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
