using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Чтение и разбор тел запросов консоли (JSON или форма). Любая некорректность (не JSON,
/// не объект, нет поля, поле пустое или слишком длинное) даёт <see cref="ConsoleRequestException"/>
/// с кодом службы. Содержимое тела в сообщение исключения не попадает.
/// </summary>
public sealed class ConsoleRequests
{
    /// <summary>Наибольший размер разбираемого тела запроса в байтах: запросы консоли занимают единицы килобайт.</summary>
    public const int MaxBodyBytes = 64 * 1024;

    /// <summary>Наибольшая длина строкового поля запроса.</summary>
    public const int MaxFieldLength = 256;

    /// <summary>Наибольшая длина поля, несущего токен (JWT занимает один-два килобайта).</summary>
    public const int MaxTokenLength = 8 * 1024;

    /// <summary>Наибольшее число запросов токенов в одном теле.</summary>
    public const int MaxTokenRequests = 32;

    /// <summary>Текст ошибки протокола для некорректного параметра.</summary>
    public const string InvalidParameterMessage = "Invalid parameter in request.";

    private readonly string _invalidParameterCode;

    /// <summary>Создаёт читатель с кодом ошибки протокола для некорректных параметров.</summary>
    public ConsoleRequests(string invalidParameterCode)
    {
        ArgumentException.ThrowIfNullOrEmpty(invalidParameterCode);
        _invalidParameterCode = invalidParameterCode;
    }

    /// <summary>Читает тело как JSON и возвращает корневой элемент. Не JSON или не разобралось: отказ.</summary>
    public async Task<JsonElement> ReadJsonAsync(HttpContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.Request.HasJsonContentType())
        {
            throw Invalid();
        }

        try
        {
            using var reader = new StreamReader(
                context.Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 1024, leaveOpen: true);
            var text = await reader.ReadToEndAsync(cancellationToken);
            return ParseJson(text);
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException)
        {
            // Ошибка разбора может содержать кусок тела: в журнал она не попадает.
            throw Invalid();
        }
    }

    /// <summary>Разбирает текст JSON. Не разобрался: отказ.</summary>
    public JsonElement ParseJson(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            throw Invalid();
        }
    }

    /// <summary>Читает тело как форму. Не форма или не разобралась: отказ.</summary>
    public async Task<IFormCollection> ReadFormAsync(HttpContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.Request.HasFormContentType)
        {
            throw Invalid();
        }

        try
        {
            return await context.Request.ReadFormAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentException or InvalidOperationException)
        {
            throw Invalid();
        }
    }

    /// <summary>Возвращает значение свойства, если оно есть; иначе отказ.</summary>
    public JsonElement RequireProperty(JsonElement element, string name)
    {
        _ = RequireObject(element);
        if (element.TryGetProperty(name, out var value))
        {
            return value;
        }

        throw Invalid();
    }

    /// <summary>Возвращает элемент, если это объект JSON; иначе отказ.</summary>
    public JsonElement RequireObject(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            return element;
        }

        throw Invalid();
    }

    /// <summary>
    /// Возвращает свойство-массив из 1 до <see cref="MaxTokenRequests"/> элементов; иначе отказ.
    /// </summary>
    public JsonElement RequireArray(JsonElement element, string name)
    {
        var value = RequireProperty(element, name);
        if (value.ValueKind == JsonValueKind.Array && value.GetArrayLength() is > 0 and <= MaxTokenRequests)
        {
            return value;
        }

        throw Invalid();
    }

    /// <summary>Возвращает непустое строковое свойство разумной длины; иначе отказ.</summary>
    public string RequireString(JsonElement element, string name) => RequireString(element, name, MaxFieldLength);

    /// <summary>Возвращает непустое строковое свойство не длиннее <paramref name="maxLength"/>; иначе отказ.</summary>
    public string RequireString(JsonElement element, string name, int maxLength)
    {
        var value = RequireProperty(element, name);
        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        if (IsAcceptable(text, maxLength))
        {
            return text!;
        }

        throw Invalid();
    }

    /// <summary>Возвращает логическое свойство или false, если его нет или оно не логическое.</summary>
    public bool OptionalBool(JsonElement element, string name)
    {
        _ = RequireObject(element);
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
    }

    /// <summary>Возвращает непустое значение поля формы разумной длины; иначе отказ.</summary>
    public string RequireString(IFormCollection form, string name) => RequireString(form, name, MaxFieldLength);

    /// <summary>Возвращает непустое значение поля формы не длиннее <paramref name="maxLength"/>; иначе отказ.</summary>
    public string RequireString(IFormCollection form, string name, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (form.TryGetValue(name, out var values) && IsAcceptable(values.ToString(), maxLength))
        {
            return values.ToString();
        }

        throw Invalid();
    }

    /// <summary>
    /// Возвращает значение поля формы или null, если поля нет или оно пустое. Слишком
    /// длинное значение: отказ.
    /// </summary>
    public string? OptionalString(IFormCollection form, string name, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (!form.TryGetValue(name, out var values))
        {
            return null;
        }

        var text = values.ToString();
        if (text.Length == 0)
        {
            return null;
        }

        if (!IsAcceptable(text, maxLength))
        {
            throw Invalid();
        }

        return text;
    }

    /// <summary>Возвращает значение поля формы как true, если оно равно <c>true</c> без учёта регистра.</summary>
    public bool OptionalBool(IFormCollection form, string name)
    {
        ArgumentNullException.ThrowIfNull(form);
        return form.TryGetValue(name, out var values) && bool.TryParse(values.ToString(), out var value) && value;
    }

    private ConsoleRequestException Invalid() => new(_invalidParameterCode, InvalidParameterMessage);

    private static bool IsAcceptable(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength;
}
