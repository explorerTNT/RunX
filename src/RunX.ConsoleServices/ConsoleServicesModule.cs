using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using RunX.Admin.Ports;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServices.Ports;
using RunX.Identity;
using RunX.Identity.Adapters.Memory;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.ConsoleServices;

/// <summary>
/// Фабрика конфигурации ConsoleServices: единственное место, где ядро соединяется с адаптерами.
/// Ядро (домен и порты) не ссылается на адаптеры, поэтому хранилища вызовов и аккаунтов,
/// ключ подписи, источник случайности и время заменяются без правки ядра: достаточно
/// зарегистрировать другие реализации портов до вызова
/// <see cref="AddConsoleServices(IServiceCollection, IConfiguration, IHostEnvironment)"/>.
/// </summary>
/// <remarks>
/// Набор по умолчанию: вызовы, аккаунты консоли, коды и сессии в памяти процесса, ключ
/// RSA 2048 из PEM-файла (создаётся, если файла нет), системный стойкий генератор,
/// системные часы. Подключение в две строки: <c>builder.Services.AddConsoleServices(builder.Configuration)</c>
/// до <c>Build()</c> и <c>app.MapConsoleServices()</c> после него.
/// </remarks>
public static class ConsoleServicesModule
{
    /// <summary>
    /// Регистрирует службы консоли по секции <c>ConsoleServices</c> конфигурации и окружению хоста
    /// из коллекции сервисов. Ошибка ключа или настроек останавливает хост при запуске.
    /// </summary>
    /// <returns>Нормализованные настройки: путь к ключу становится полным.</returns>
    public static ConsoleServicesOptions AddConsoleServices(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        return services.AddConsoleServices(configuration, FindEnvironment(services));
    }

    /// <summary>
    /// Регистрирует службы консоли по секции <c>ConsoleServices</c> конфигурации и заданному
    /// окружению. Без <c>ConsoleServices:KeyPath</c> в среде Development используется временный
    /// ключ, вне Development выбрасывается исключение.
    /// </summary>
    /// <returns>Нормализованные настройки: путь к ключу становится полным.</returns>
    /// <exception cref="InvalidOperationException">Вне Development не задан <c>ConsoleServices:KeyPath</c>.</exception>
    public static ConsoleServicesOptions AddConsoleServices(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var bound = configuration.GetSection(ConsoleServicesOptions.SectionName).Get<ConsoleServicesOptions>() ?? new ConsoleServicesOptions();
        var options = bound with
        {
            KeyPath = NormalizeKeyPath(bound.KeyPath, environment.ContentRootPath),
            BrowserBridgeOrigin = NormalizeBridgeOrigin(bound.BrowserBridgeOrigin),
        };

        // Ключ читается или создаётся здесь, а не при первом запросе: плохой ключ или неописуемый
        // каталог останавливают хост при запуске с понятной причиной.
        var keySource = CreateKeySource(options, environment);
        var signer = keySource.GetSigner();

        services.AddSingleton(options);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IConsoleRandom, SystemConsoleRandom>();
        services.AddSingleton<IConsoleDigest, SystemConsoleDigest>();
        services.AddSingleton<IDauthChallengeStore, InMemoryDauthChallengeStore>();
        services.AddSingleton(keySource);
        // Через фабрику: контейнер освобождает ключ подписи при остановке хоста.
        services.AddSingleton<ITokenSigner>(_ => signer);
        services.AddSingleton<JwtWriter>();
        services.AddSingleton(JsonWebKeySet.FromSigner(signer));
        services.AddSingleton<ConsoleIssuerKeys>();
        services.AddSingleton<DauthChallengeService>();
        services.AddSingleton<DauthTokenService>();
        services.AddSingleton<AauthTokenService>();
        services.AddSingleton<PenneRegistrationService>();
        AddAccounts(services, options);
        services.AddHostedService<ConsoleServicesStartupNotice>();
        return options;
    }

    /// <summary>
    /// Службы привязки аккаунта RunX: хранилища в памяти процесса, токены, пользователи
    /// консоли, коды и профили. Аккаунты RunX приходят из Identity: если хост ещё не
    /// подключил хранилища Identity (в RunX.Infrastructure их пока нет), работает
    /// временное хранилище в памяти. Защита форм от подделки запросов регистрируется
    /// здесь же, чтобы модуль работал и без панели; настройки защиты задаёт панель.
    /// </summary>
    private static void AddAccounts(IServiceCollection services, ConsoleServicesOptions options)
    {
        // Хранилища Identity создаются здесь одним набором: выдача кодов привязки ищет аккаунт по нику
        // через хранилище аккаунтов, если хост не подключил собственное.
        var identityStores = InMemoryIdentityStores.Create();
        services.TryAddSingleton(_ => IdentityModule.CreateServices(identityStores));
        services.TryAddSingleton(identityStores.Accounts);
        services.TryAddSingleton(provider => provider.GetRequiredService<IdentityServices>().Registration);
        services.TryAddSingleton(provider => provider.GetRequiredService<IdentityServices>().SignIn);
        services.TryAddSingleton(provider => provider.GetRequiredService<IdentityServices>().AccountDirectory);

        services.AddSingleton<IBaasAccountStore, InMemoryBaasAccountStore>();
        services.AddSingleton<IAuthorizationCodeStore, InMemoryAuthorizationCodeStore>();
        services.AddSingleton<AccountTokenReader>();
        services.AddSingleton<BaasTokenService>();
        services.AddSingleton<BaasAccountService>();
        services.AddSingleton<BaasLoginService>();
        services.AddSingleton<AccountTokenIssuer>();
        // Коды привязки консоли: случайные значения, в памяти процесса хранятся их хеши.
        services.AddSingleton<ILinkCodeStore, InMemoryLinkCodeStore>();
        services.AddSingleton<AccountLinkCodeService>();
        services.AddSingleton<AccountTokenService>();
        services.AddSingleton<IConsoleLinkCodes, ConsoleLinkCodeIssuer>();
        services.AddSingleton<AccountAuthorizationService>();
        // Привязка из домашней программы RunX Link: проверка пароля и выдача кода привязки.
        services.AddSingleton<ConsoleLinkService>();
        services.AddSingleton<AccountProfileService>();
        services.AddSingleton<ConsoleAvatarImage>();
        services.AddSingleton<ConsoleAntiforgeryFilter>();
        services.AddAntiforgery();

        // Мост входа в браузере консоли принимает запросы со страницы, открытой по другому адресу.
        if (options.BrowserBridgeOrigin is not null)
        {
            services.AddCors(cors => cors.AddPolicy(
                ConsoleServicesOptions.BrowserBridgeCorsPolicy,
                policy => policy.WithOrigins([.. options.BrowserBridgePageOrigins])
                    .WithMethods(HttpMethods.Post)
                    .WithHeaders("Content-Type", "Accept")));
        }
    }

    /// <summary>Добавляет маршруты служб консоли. Вызывается после <c>Build()</c>, порядок относительно панели не важен.</summary>
    public static IEndpointRouteBuilder MapConsoleServices(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        var filter = ActivatorUtilities.GetServiceOrCreateInstance<ConsoleEndpointFilter>(routes.ServiceProvider);

        // Службы, которые разбирают тело запроса: тело ограничено, чтобы запрос не занял память.
        var parsed = routes.MapGroup(string.Empty)
            .AddEndpointFilter(filter.InvokeAsync)
            .WithMetadata(new ConsoleRequestSizeLimit(ConsoleRequests.MaxBodyBytes));
        CertificateEndpoints.Map(parsed);
        DauthEndpoints.Map(parsed);
        AauthEndpoints.Map(parsed);
        BaasEndpoints.Map(parsed);
        BaasFriendEndpoints.Map(parsed);
        AccountsEndpoints.Map(parsed, parsed);
        ConsoleLoginBridgeEndpoints.Map(parsed, routes.ServiceProvider.GetRequiredService<ConsoleServicesOptions>());
        ConsoleLinkEndpoints.Map(parsed);
        ProfileEndpoints.Map(parsed);

        // Канал уведомлений читает тело только при связывании с аккаунтом.
        PenneEndpoints.Map(parsed);

        // Проверка членства включается настройкой (по умолчанию включена); без неё и для остальных
        // служб с невыясненным форматом отвечает заглушка с 404, через которую запросы попадают
        // в журнал отладки.
        if (routes.ServiceProvider.GetRequiredService<ConsoleServicesOptions>().MembershipActive)
        {
            MembershipEndpoints.Map(parsed);
        }

        PendingServiceEndpoints.Map(parsed);

        // Страницы RunX на месте магазина и приложения Nintendo Switch Online.
        PlaceholderPageEndpoints.Map(parsed);

        // Тела запросов лицензий не читаются, поэтому предел размера к ним не относится.
        var licenses = routes.MapGroup(string.Empty).AddEndpointFilter(filter.InvokeAsync);
        DragonsEndpoints.Map(licenses);
        VermillionEndpoints.Map(licenses);

        // Изображение профиля приходит в base64: ему нужен больший предел тела.
        var uploads = routes.MapGroup(string.Empty)
            .AddEndpointFilter(filter.InvokeAsync)
            .WithMetadata(new ConsoleRequestSizeLimit(BaasUserEndpoints.UploadBodyLimit));
        BaasUserEndpoints.Map(parsed, uploads);
        AvatarEndpoints.Map(parsed);
        return routes;
    }

    /// <summary>
    /// Адрес сервера RunX для моста входа: только https и без завершающей косой черты. Иначе хост
    /// не запускается: пароль не должен уходить по обычному HTTP на сервер RunX.
    /// </summary>
    private static string? NormalizeBridgeOrigin(string? origin)
    {
        if (origin is null)
        {
            return null;
        }

        var trimmed = origin.TrimEnd('/');
        if (!trimmed.StartsWith("https://", StringComparison.Ordinal) || trimmed.Length == "https://".Length)
        {
            throw new InvalidOperationException(
                "ConsoleServices:BrowserBridgeOrigin должен начинаться с https://, например https://runx.example.com.");
        }

        return trimmed;
    }

    private static ITokenKeySource CreateKeySource(ConsoleServicesOptions options, IHostEnvironment environment)
    {
        if (options.KeyPath is { } keyPath)
        {
            return new PemFileTokenKeySource(keyPath);
        }

        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "ConsoleServices:KeyPath не задан: вне среды Development ключ подписи токенов обязан храниться в файле. "
                + "Задайте путь к PEM-файлу, например ConsoleServices__KeyPath=/var/lib/runx/console-services/rsa.pem.");
        }

        return new EphemeralTokenKeySource();
    }

    // Относительный путь считается от корневого каталога приложения, а не от текущего каталога процесса.
    private static string? NormalizeKeyPath(string? keyPath, string contentRootPath)
    {
        if (string.IsNullOrWhiteSpace(keyPath))
        {
            return null;
        }

        var trimmed = keyPath.Trim();
        return Path.GetFullPath(trimmed, contentRootPath);
    }

    // Оба варианта хоста (WebApplicationBuilder и HostApplicationBuilder) регистрируют окружение
    // как готовый экземпляр до Build(); действует последняя регистрация.
    private static IHostEnvironment FindEnvironment(IServiceCollection services)
    {
        for (var index = services.Count - 1; index >= 0; index--)
        {
            var descriptor = services[index];
            if (descriptor.ServiceType == typeof(IHostEnvironment) && descriptor.ImplementationInstance is IHostEnvironment environment)
            {
                return environment;
            }
        }

        throw new InvalidOperationException(
            "В коллекции сервисов нет окружения хоста. Вызовите AddConsoleServices(configuration, environment) и передайте окружение явно.");
    }
}
