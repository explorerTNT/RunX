using System.Text.Json;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Снимок пользователей устройства (<c>POST /1.0.0/devices/snapshot</c>): консоль
/// присылает идентификаторы пользователей, о которых помнит, и спрашивает, кто из них
/// удалён. RunX никогда не сообщает об удалении: среди идентификаторов может быть
/// пользователь, привязанный к настоящему серверу, и консоль сбросила бы связь.
/// </summary>
public static class BaasSnapshot
{
    /// <summary>Наибольшее число идентификаторов в одном запросе.</summary>
    public const int MaxUserIds = 512;

    private const int MaxIdLength = 64;

    /// <summary>Читает идентификаторы пользователей из тела запроса.</summary>
    /// <exception cref="FormatException">Тело не содержит список идентификаторов.</exception>
    public static IReadOnlyList<string> ReadUserIds(JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object
            || !body.TryGetProperty("userIds", out var ids)
            || ids.ValueKind != JsonValueKind.Array
            || ids.GetArrayLength() > MaxUserIds)
        {
            throw new FormatException("В запросе нет списка идентификаторов пользователей.");
        }

        var result = new List<string>(ids.GetArrayLength());
        foreach (var id in ids.EnumerateArray())
        {
            if (id.ValueKind != JsonValueKind.String || id.GetString() is not { Length: > 0 and <= MaxIdLength } value)
            {
                throw new FormatException("Идентификатор пользователя в запросе некорректен.");
            }

            result.Add(value);
        }

        return result;
    }

    /// <summary>Собирает ответ: никто не удалён, все пользователи остаются на консоли.</summary>
    public static IReadOnlyDictionary<string, object> Persistent(IReadOnlyList<string> userIds) =>
        new Dictionary<string, object>
        {
            ["deletedUserIds"] = Array.Empty<string>(),
            ["persistentUserIds"] = userIds,
        };
}
