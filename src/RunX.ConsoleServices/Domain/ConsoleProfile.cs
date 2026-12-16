namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Общие сведения профиля аккаунта RunX для консоли. В аккаунте RunX хранятся только ник
/// и хеш пароля, поэтому страна, язык, дата рождения и часовой пояс в профиле для консоли
/// постоянные: дата рождения совершеннолетнего, чтобы консоль не считала аккаунт детским.
/// </summary>
public static class ConsoleProfile
{
    /// <summary>Страна профиля: код ISO 3166-1 alpha-2.</summary>
    public const string Country = "RU";

    /// <summary>Язык профиля.</summary>
    public const string Language = "ru-RU";

    /// <summary>Дата рождения профиля: совершеннолетний пользователь.</summary>
    public const string Birthday = "2000-01-01";

    /// <summary>Пол профиля: не указан.</summary>
    public const string Gender = "unknown";

    /// <summary>Идентификатор часового пояса профиля.</summary>
    public const string TimezoneId = "Europe/Moscow";

    /// <summary>Краткое имя часового пояса.</summary>
    public const string TimezoneName = "MSK";

    /// <summary>Смещение часового пояса от UTC в текстовой записи.</summary>
    public const string TimezoneOffset = "+03:00";

    /// <summary>Смещение часового пояса от UTC в секундах.</summary>
    public const int TimezoneOffsetSeconds = 3 * 60 * 60;
}
