namespace RunX.Admin.Domain;

/// <summary>
/// Строка настроек для просмотра. Секретная строка создаётся только фабрикой
/// <see cref="Secret"/>, которая не принимает значение: секрет в принципе не может
/// попасть в модель страницы.
/// </summary>
public sealed record SettingEntry
{
    private SettingEntry(string key, string value, bool isSecret, string description)
    {
        Key = key;
        Value = value;
        IsSecret = isSecret;
        Description = description;
    }

    /// <summary>Чем заменяется секретное значение.</summary>
    public const string SecretMask = "••••••••";

    /// <summary>Ключ настройки в конфигурации.</summary>
    public string Key { get; }

    /// <summary>Значение или <see cref="SecretMask"/> для секрета.</summary>
    public string Value { get; }

    /// <summary>Значение секретное и не показывается.</summary>
    public bool IsSecret { get; }

    /// <summary>Пояснение на русском.</summary>
    public string Description { get; }

    /// <summary>Обычная настройка, значение видно.</summary>
    public static SettingEntry Public(string key, string value, string description) =>
        new(key, value, false, description);

    /// <summary>Секретная настройка: значение скрыто маской.</summary>
    public static SettingEntry Secret(string key, string description) =>
        new(key, SecretMask, true, description);
}
