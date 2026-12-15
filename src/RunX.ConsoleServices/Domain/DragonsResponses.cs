namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Ответы dragons без лицензий. RunX не проверяет право на игру и не заявляет, что проверяет:
/// консоли отвечают, что перенос лицензий завершён, а списки лицензий пусты. Право на онлайн
/// подтверждает пустой ответ 200 на запрос <c>elicenses/exercise</c>.
/// </summary>
public static class DragonsResponses
{
    /// <summary>Состояние переноса лицензий: перенесены, переносить нечего.</summary>
    public static IReadOnlyDictionary<string, object> MigrationState() =>
        new Dictionary<string, object>
        {
            ["state"] = "COMPLETED",
            ["migration_state"] = "NONE",
        };

    /// <summary>Публикация архивов лицензий: архивов нет.</summary>
    public static IReadOnlyDictionary<string, object> EmptyElicenseArchives() =>
        new Dictionary<string, object>
        {
            ["elicense_archives"] = Array.Empty<string>(),
        };

    /// <summary>Публикация лицензий, привязанных к консоли: лицензий нет.</summary>
    public static IReadOnlyDictionary<string, object> EmptyElicenses() =>
        new Dictionary<string, object>
        {
            ["elicenses"] = Array.Empty<object>(),
        };
}
