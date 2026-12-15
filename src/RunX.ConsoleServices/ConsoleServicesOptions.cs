namespace RunX.ConsoleServices;

/// <summary>
/// Настройки служб консоли из секции <c>ConsoleServices</c> конфигурации. Сам ключ в
/// репозиторий не попадает: путь к нему задаётся в переменных окружения боевого окружения.
/// </summary>
public sealed record ConsoleServicesOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "ConsoleServices";

    /// <summary>
    /// Путь к файлу закрытого ключа RSA в PEM. Относительный путь считается от корневого каталога
    /// приложения. Если файла нет, ключ создаётся и сохраняется по этому пути. Без пути в среде
    /// Development используется временный ключ, вне Development хост не запускается.
    /// </summary>
    public string? KeyPath { get; init; }
}
