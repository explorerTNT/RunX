using System.Text.Json;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Общие настройки JSON служб консоли: имена полей в стиле snake_case, как в протоколе
/// (<c>device_auth_token</c>, <c>expires_in</c>). Заголовок и полезная нагрузка токенов
/// и ответы служб сериализуются одним способом.
/// </summary>
public static class ConsoleJson
{
    /// <summary>Настройки сериализации: свойства в snake_case, без отступов.</summary>
    public static JsonSerializerOptions Options { get; } = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
}
