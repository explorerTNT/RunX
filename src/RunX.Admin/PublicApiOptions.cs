namespace RunX.Admin;

/// <summary>
/// Настройки публичных маршрутов для сайта проекта из секции <c>RunX</c> конфигурации: источник
/// страницы сайта, которому разрешены межсайтовые запросы, имя сервера RunX, на котором маршруты
/// отвечают, и пределы частоты с одного адреса. Нормализуются и проверяются при подключении
/// (<see cref="PublicApiServiceCollectionExtensions.AddPublicApi"/>).
/// </summary>
public sealed record PublicApiOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "RunX";

    /// <summary>Имя политики межсайтовых запросов для страницы сайта.</summary>
    public const string CorsPolicy = "RunXPublicSite";

    /// <summary>Источник страницы сайта проекта по умолчанию: GitHub Pages.</summary>
    public const string DefaultSiteOrigin = "https://explorertnt.github.io";

    /// <summary>
    /// Источник страницы сайта, которая обращается к публичным маршрутам из браузера, например
    /// <c>https://explorertnt.github.io</c>: только https, без пути и завершающей косой черты.
    /// Другим источникам браузер не разрешит прочитать ответ.
    /// </summary>
    public string PublicSiteOrigin { get; init; } = DefaultSiteOrigin;

    /// <summary>
    /// Имя сервера RunX, на котором публичные маршруты отвечают (заголовок Host), например
    /// <c>runx.example.com</c>, без схемы и порта. На именах серверов Nintendo маршруты не отвечают.
    /// Пусто: публичные маршруты выключены и путей нет.
    /// </summary>
    public string ServerHost { get; init; } = string.Empty;

    /// <summary>Сколько запросов статуса с одного адреса разрешено в минуту.</summary>
    public int StatusRequestsPerMinute { get; init; } = 30;

    /// <summary>Сколько регистраций с одного адреса разрешено в минуту.</summary>
    public int RegistrationsPerMinute { get; init; } = 5;
}
