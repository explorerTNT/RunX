using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Структура запроса консоли для журнала отладки: наличие токена в заголовке
/// <c>Authorization</c>, имена cookie без значений, пользовательский агент, имена
/// параметров строки запроса, формы и полей JSON с их типами. Значения не записываются, кроме параметров запроса
/// авторизации без идентификаторов (клиент, адрес возврата, тип ответа, права, тема):
/// по ним видно, какой поток консоли пришёл. Токены, коды, <c>state</c>, <c>nonce</c>
/// и идентификаторы в журнал не попадают.
/// </summary>
public static class ConsoleRequestShape
{
    /// <summary>Наибольшее число байт тела, которое читается для описания.</summary>
    public const int MaxBodyBytes = 8 * 1024;

    private const int MaxValueLength = 80;

    private const int MaxDepth = 3;

    private const int MaxProperties = 32;

    /// <summary>Параметры, значения которых записываются: они описывают поток, а не пользователя.</summary>
    public static readonly HashSet<string> PublicValues = new(StringComparer.Ordinal)
    {
        "client_id", "redirect_uri", "response_type", "scope", "theme", "grant_type", "idp", "prompt", "response_mode",
        "code_challenge_method", "session_token_code_challenge_method",
    };

    /// <summary>
    /// Собирает описание запроса одной строкой. Тело читается из буфера, если обработчик
    /// уже прошёл и буфер включён (<c>EnableBuffering</c>); иначе тело не читается.
    /// </summary>
    public static async Task<string> DescribeAsync(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var parts = new List<string>(4);
        if (request.Headers.Authorization.Count > 0)
        {
            parts.Add("токен доступа в заголовке");
        }

        var cookies = DescribeCookies(request.Headers.Cookie.ToString());
        if (cookies.Length > 0)
        {
            parts.Add("cookie: " + cookies);
        }

        var agent = OneLine(request.Headers.UserAgent.ToString());
        if (agent.Length > 0)
        {
            parts.Add("агент " + Clip(agent));
        }

        parts.Add(DescribeQuery(request.Query));
        parts.Add(await DescribeBodyAsync(request));
        return string.Join("; ", parts);
    }

    /// <summary>Возвращает отсортированные имена cookie из заголовка <c>Cookie</c> без значений или пустую строку.</summary>
    public static string DescribeCookies(string header)
    {
        ArgumentNullException.ThrowIfNull(header);
        var names = header.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => OneLine(part.Split('=')[0]))
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names);
    }

    /// <summary>Описывает параметры строки запроса или формы: имена, а для открытых имён и значения.</summary>
    public static string DescribeQuery(IEnumerable<KeyValuePair<string, StringValues>> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        var described = Names(parameters);
        return described.Length == 0 ? "параметров нет" : "параметры " + described;
    }

    // Отсортированные имена; у открытых имён через знак равенства значение.
    private static string Names(IEnumerable<KeyValuePair<string, StringValues>> parameters)
    {
        var names = parameters.Select(pair =>
            pair.Key + (PublicValues.Contains(pair.Key) ? "=" + PublicValue(pair.Value.ToString()) : string.Empty)).ToList();
        names.Sort(StringComparer.Ordinal);
        return string.Join(", ", names);
    }

    /// <summary>Описывает тело по типу содержимого: форма, JSON (поля и типы) или размер.</summary>
    public static string DescribeBody(string? contentType, string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.Length == 0)
        {
            return "тела нет";
        }

        var type = contentType?.Split(';')[0].Trim().ToLowerInvariant() ?? string.Empty;
        return type switch
        {
            "application/x-www-form-urlencoded" => "форма: " + Names(QueryHelpers.ParseQuery(body)),
            "application/json" or "application/json-patch+json" or "application/merge-patch+json" => "JSON " + DescribeJson(body),
            _ => "тело " + body.Length + " байт" + (type.Length > 0 ? ", тип " + Clip(type) : string.Empty),
        };
    }

    /// <summary>Описывает структуру JSON: имена полей, типы, длины строк, число элементов массива.</summary>
    public static string DescribeJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            using var document = JsonDocument.Parse(json);
            return Shape(document.RootElement, 0);
        }
        catch (JsonException)
        {
            return "не разобран";
        }
    }

    private static async Task<string> DescribeBodyAsync(HttpRequest request)
    {
        var length = request.ContentLength;
        if (length == 0)
        {
            return "тела нет";
        }

        var stream = request.Body;
        if (!stream.CanSeek)
        {
            return "тело не прочитано";
        }

        try
        {
            stream.Position = 0;
            using var reader = new StreamReader(
                stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
            var buffer = new char[MaxBodyBytes];
            var read = await reader.ReadBlockAsync(buffer.AsMemory());
            return DescribeBody(request.ContentType, new string(buffer, 0, read));
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or NotSupportedException)
        {
            return "тело не прочитано";
        }
    }

    // Глубина ограничена: достаточно видеть поля верхних уровней, вложенные показаны кратко.
    private static string Shape(JsonElement element, int depth)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (depth >= MaxDepth)
                {
                    return "{...}";
                }

                var properties = element.EnumerateObject().ToList();
                var shown = properties.Take(MaxProperties).Select(property => property.Name + ": " + Shape(property.Value, depth + 1));
                return "{" + string.Join(", ", shown) + (properties.Count > MaxProperties ? ", ..." : string.Empty) + "}";
            case JsonValueKind.Array:
                var count = element.GetArrayLength();
                return count == 0 ? "[0]" : "[" + count + " x " + Shape(element[0], depth + 1) + "]";
            case JsonValueKind.String:
                return "строка(" + element.GetString()!.Length + ")";
            case JsonValueKind.Number:
                return "число";
            case JsonValueKind.True:
            case JsonValueKind.False:
                return "логическое";
            default:
                return "null";
        }
    }

    // Значение открытого параметра записывается только короткое и печатное: иначе это не имя клиента.
    private static string PublicValue(string value)
    {
        var text = OneLine(value);
        if (text.Length == 0)
        {
            return "пусто";
        }

        return text.Length > MaxValueLength || text.Any(character => character < ' ' || character > '~') ? "<скрыто>" : text;
    }

    private static string Clip(string value) => value.Length > MaxValueLength ? value[..MaxValueLength] : value;

    private static string OneLine(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            builder.Append(character is >= ' ' and <= '~' ? character : ' ');
        }

        return builder.ToString().Trim();
    }
}
