using System.Globalization;
using RunX.Admin.Domain;

namespace RunX.Admin.Pages;

/// <summary>
/// Форматирование значений для интерфейса панели на русском: время в UTC, длительности,
/// роли и короткие идентификаторы.
/// </summary>
public static class AdminFormat
{
    private const string TimeFormat = "dd.MM.yyyy HH:mm:ss";

    /// <summary>Время в UTC в виде «дд.мм.гггг чч:мм:сс UTC».</summary>
    public static string Time(DateTimeOffset value) =>
        value.ToString(TimeFormat, CultureInfo.InvariantCulture) + " UTC";

    /// <summary>Время или прочерк, если значения нет.</summary>
    public static string TimeOrNull(DateTimeOffset? value) => value is { } time ? Time(time) : "нет";

    /// <summary>Длительность словами: «2 д 3 ч 4 мин».</summary>
    public static string Duration(TimeSpan value)
    {
        var total = value < TimeSpan.Zero ? TimeSpan.Zero : value;
        var parts = new List<string>();
        if (total.Days > 0)
        {
            parts.Add($"{total.Days} д");
        }

        if (total.Hours > 0)
        {
            parts.Add($"{total.Hours} ч");
        }

        parts.Add($"{total.Minutes} мин");
        return string.Join(" ", parts);
    }

    /// <summary>Русское название роли аккаунта.</summary>
    public static string RoleName(AccountRole role) => role switch
    {
        AccountRole.User => "Игрок",
        AccountRole.Moderator => "Модератор",
        _ => role.ToString(),
    };

    /// <summary>Русское название состояния аккаунта.</summary>
    public static string StateName(AccountState state) => state switch
    {
        AccountState.Active => "Активен",
        AccountState.Disabled => "Заблокирован",
        AccountState.Deleted => "Удалён",
        _ => state.ToString(),
    };

    /// <summary>
    /// Идентификатор аккаунта RunX в шестнадцатеричной форме (16 цифр), как его пишут модули;
    /// GUID вымышленных данных показывается как есть.
    /// </summary>
    public static string AccountId(Guid id) => RunXAccountId.Format(id);

    /// <summary>Идентификатор для таблицы: форма RunX целиком или начало GUID вымышленных данных.</summary>
    public static string AccountIdShort(Guid id) =>
        RunXAccountId.ToValue(id) is { } value ? value.ToString("x16") : ShortId(id);

    /// <summary>Первые двенадцать символов идентификатора без дефисов, для таблиц.</summary>
    public static string ShortId(Guid id) => id.ToString("N")[..12];

    /// <summary>
    /// Сокращает значение, если это GUID, иначе показывает как есть: в поле объекта аудита
    /// бывает идентификатор или имя администратора.
    /// </summary>
    public static string ShortIdOrText(string value) =>
        Guid.TryParseExact(value, "D", out var id) ? ShortId(id) : value;

    /// <summary>Строка или прочерк, если она пуста.</summary>
    public static string OrDash(string? value) => string.IsNullOrWhiteSpace(value) ? "нет" : value;
}
