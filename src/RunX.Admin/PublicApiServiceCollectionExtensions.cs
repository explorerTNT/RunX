using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RunX.Admin.Adapters;
using RunX.Admin.Ports;

namespace RunX.Admin;

/// <summary>
/// Подключение публичных маршрутов для сайта проекта: настройки из секции <c>RunX</c>, политика
/// межсайтовых запросов для источника страницы сайта, политики скорости и кеш статуса.
/// Вызывается после <see cref="AdminServiceCollectionExtensions.AddAdmin"/> (ограничитель
/// скорости панели общий: сюда добавляются его публичные политики), затем
/// <see cref="PublicApiApplicationBuilderExtensions.UsePublicApi"/> и
/// <see cref="PublicApiEndpointRouteBuilderExtensions.MapPublicApi"/>.
/// </summary>
public static class PublicApiServiceCollectionExtensions
{
    /// <summary>
    /// Регистрирует публичные маршруты и возвращает нормализованные настройки: источник сайта
    /// без завершающей косой черты, имя сервера без пробелов по краям. Ошибка настроек
    /// останавливает хост при запуске.
    /// </summary>
    public static PublicApiOptions AddPublicApi(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var bound = configuration.GetSection(PublicApiOptions.SectionName).Get<PublicApiOptions>() ?? new PublicApiOptions();
        var options = bound with
        {
            PublicSiteOrigin = NormalizeSiteOrigin(bound.PublicSiteOrigin),
            ServerHost = NormalizeServerHost(bound.ServerHost),
        };

        // Страница сайта открыта на другом источнике: только она получает заголовки CORS.
        // Учётные данные (cookie) не разрешены: маршрутам они не нужны.
        services.AddCors(cors => cors.AddPolicy(
            PublicApiOptions.CorsPolicy,
            policy => policy
                .WithOrigins(options.PublicSiteOrigin)
                .WithMethods(HttpMethods.Get, HttpMethods.Post, HttpMethods.Options)
                .WithHeaders("Content-Type")));

        // Общий с панелью ограничитель скорости получает две публичные политики; его обработчик
        // отказа заменяется на тот, что отвечает публичным маршрутам JSON-ошибкой, а остальное
        // передаёт обработчику панели.
        services.AddRateLimiter(limiter =>
        {
            limiter.AddPolicy(PublicApiRateLimit.StatusPolicyName, PublicApiRateLimit.CreateStatusPartitioner(options));
            limiter.AddPolicy(PublicApiRateLimit.RegisterPolicyName, PublicApiRateLimit.CreateRegisterPartitioner(options));
            limiter.OnRejected = PublicApiRateLimit.OnRejected;
        });

        services.AddSingleton(options);
        services.AddSingleton<IPublicStatus, PublicStatusCache>();
        return options;
    }

    // Источник обязан быть адресом по https без пути: страница сайта не открывается по http,
    // а путь или параметр браузер источника не узнает.
    private static string NormalizeSiteOrigin(string? origin)
    {
        var trimmed = (origin ?? string.Empty).Trim().TrimEnd('/');
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.UserInfo.Length == 0
            && uri.PathAndQuery == "/"
            && uri.Fragment.Length == 0)
        {
            return trimmed;
        }

        throw new InvalidOperationException(
            "RunX:PublicSiteOrigin должен быть источником по https без пути, например " + PublicApiOptions.DefaultSiteOrigin + ".");
    }

    // Имя сервера задаётся одним именем, без схемы, пути и порта: в конфигурации прокси это то же
    // имя, что в RUNX_DOMAIN. Пустое имя выключает публичные маршруты.
    private static string NormalizeServerHost(string? host)
    {
        var trimmed = (host ?? string.Empty).Trim();
        if (trimmed.Length == 0 || Uri.CheckHostName(trimmed) != UriHostNameType.Unknown)
        {
            return trimmed;
        }

        throw new InvalidOperationException(
            "RunX:ServerHost должен быть именем сервера RunX без схемы, пути и порта, например runx.example.com.");
    }
}
