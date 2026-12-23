using Microsoft.Extensions.Hosting;

namespace RunX.ConsoleServicesTests.Support;

/// <summary>
/// Настройки тестового хоста служб консоли: окружение, путь к ключу и сбор журнала.
/// </summary>
internal sealed record ConsoleServicesTestSettings
{
    /// <summary>Окружение хоста. По умолчанию Production: модуль обязан запускаться с ключом из файла.</summary>
    public string EnvironmentName { get; init; } = Environments.Production;

    /// <summary>Путь к ключу в конфигурации. По умолчанию файл во временном каталоге, который удаляется вместе с хостом.</summary>
    public string? KeyPath { get; init; }

    /// <summary>true, чтобы не задавать путь к ключу вовсе: для проверок правил запуска.</summary>
    public bool WithoutKeyPath { get; init; }

    /// <summary>Собирает журнал всех категорий от уровня Trace, когда задан.</summary>
    public CapturingLoggerProvider? Logs { get; init; }

    /// <summary>Лимит запросов страницы входа с одного адреса в минуту, как у панели. По умолчанию 300.</summary>
    public int PageRequestsPerMinute { get; init; } = 300;

    /// <summary>Адрес сервера RunX для моста входа в браузере консоли; null: мост выключен.</summary>
    public string? BrowserBridgeOrigin { get; init; }

    /// <summary>Включённость проверки членства; null: настройка модуля по умолчанию (включена).</summary>
    public bool? MembershipActive { get; init; }
}
