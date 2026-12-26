namespace RunX.Admin;

/// <summary>
/// Уведомление о лицензии для интерфейса панели. Схема протокола NPLN перенесена из OpenPak
/// под AGPL-3.0-only, и пункт 13 этой лицензии требует предлагать пользователям, работающим
/// через сеть, исходный код развёрнутой версии; остальной код RunX под GPL-3.0.
/// </summary>
public static class AdminLicense
{
    /// <summary>Текст уведомления о лицензии.</summary>
    public const string Notice = "Схема протокола NPLN лицензирована под AGPL-3.0-only, остальное под GPL-3.0.";

    /// <summary>Адрес исходного кода развёрнутой версии.</summary>
    public const string SourceUrl = "https://github.com/explorerTNT/RunX";

    /// <summary>Подпись ссылки на исходный код.</summary>
    public const string SourceLabel = "Исходный код:";
}
