using System.Text.Json;
using System.Text.Json.Serialization;

namespace RunX.Admin;

/// <summary>
/// Настройки JSON публичных маршрутов: имена полей в camelCase, как в примерах для сайта.
/// Чтение ограничивает глубину вложенности: тело регистрации плоское.
/// </summary>
public static class PublicApiJson
{
    /// <summary>Настройки чтения тела запроса.</summary>
    public static readonly JsonSerializerOptions Reading = new(JsonSerializerDefaults.Web) { MaxDepth = 8 };

    /// <summary>Настройки записи ответов: null-поля опускаются, чтобы успешный ответ был ровно <c>{"ok":true}</c>.</summary>
    public static readonly JsonSerializerOptions Writing = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}
