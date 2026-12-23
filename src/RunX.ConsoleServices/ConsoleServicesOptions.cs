namespace RunX.ConsoleServices;

/// <summary>
/// Настройки служб консоли из секции <c>ConsoleServices</c> конфигурации. Сам ключ в
/// репозиторий не попадает: путь к нему задаётся в переменных окружения боевого окружения.
/// </summary>
public sealed record ConsoleServicesOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "ConsoleServices";

    /// <summary>Имя политики межсайтовых запросов для моста входа в браузере консоли.</summary>
    public const string BrowserBridgeCorsPolicy = "RunXConsoleLoginBridge";

    /// <summary>
    /// Путь к файлу закрытого ключа RSA в PEM. Относительный путь считается от корневого каталога
    /// приложения. Если файла нет, ключ создаётся и сохраняется по этому пути. Без пути в среде
    /// Development используется временный ключ, вне Development хост не запускается.
    /// </summary>
    public string? KeyPath { get; init; }

    /// <summary>
    /// true, чтобы при привязке консоли сохранить идентификатор пользователя, созданного
    /// самой консолью, а не переносить аккаунт устройства к постоянному пользователю
    /// аккаунта RunX. По умолчанию false. Какой из двух вариантов принимает консоль,
    /// выясняется на устройстве: настройка позволяет сменить вариант без пересборки.
    /// </summary>
    public bool FederationKeepsUserId { get; init; }

    /// <summary>
    /// true, чтобы сервер проверки членства (<c>capi.lp1.op2.nintendo.net</c>) отвечал, что
    /// у аккаунта действует подписка. Подписка в RunX не продаётся; без этого ответа консоль
    /// считает аккаунт без подписки и может не открывать онлайн-функции. По умолчанию false:
    /// запросы получает заглушка с 404, как раньше. Это решение владельца проекта.
    /// </summary>
    public bool MembershipActive { get; init; }

    /// <summary>
    /// Адрес сервера RunX по HTTPS для моста входа в браузере консоли, например
    /// <c>https://runx.example.com</c>, без завершающей косой черты. Страница входа в браузере консоли
    /// открывается по обычному HTTP, и её сценарий отправляет пароль на этот адрес по HTTPS.
    /// Null (по умолчанию): мост выключен, страница доступна только обычной формой.
    /// </summary>
    public string? BrowserBridgeOrigin { get; init; }

    /// <summary>
    /// Источники страницы входа, которым разрешено обращаться к мосту (заголовок Origin), например
    /// <c>http://runx.google.com</c>. Пусто при выключенном мосте.
    /// </summary>
    public IReadOnlyList<string> BrowserBridgePageOrigins { get; init; } = [];
}
