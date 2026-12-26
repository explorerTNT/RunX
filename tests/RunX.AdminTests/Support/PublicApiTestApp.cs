using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RunX.Admin;
using RunX.Admin.Adapters.Memory;
using RunX.Admin.Ports;
using RunX.Identity;
using RunX.Identity.Adapters.Memory;
using RunX.Identity.Domain;

namespace RunX.AdminTests.Support;

/// <summary>
/// Запущенный хост для проверок публичных маршрутов: настоящий Kestrel на свободном порту,
/// конфигурация только из памяти (чужие переменные окружения не влияют). Собран как хост проекта:
/// панель, хранилища Identity (регистрация через <c>RegistrationService</c>), публичные маршруты
/// поверх общих ограничителей скорости. Заголовок Host в запросах задаёт тест: сайт обращается
/// к серверу RunX по его имени. Пароли хешируются с малым числом итераций, чтобы тесты не ждали.
/// </summary>
internal sealed class PublicApiTestApp : IAsyncDisposable
{
    /// <summary>Имя сервера RunX, на котором публичные маршруты отвечают.</summary>
    public const string ServerHost = "runx.example.test";

    /// <summary>Имя сервера Nintendo: на нём публичные маршруты не отвечают.</summary>
    public const string NintendoHost = "accounts.nintendo.com";

    /// <summary>Источник страницы сайта, которой разрешены межсайтовые запросы.</summary>
    public const string SiteOrigin = "https://site.example.test";

    /// <summary>Путь статуса.</summary>
    public const string StatusPath = PublicStatusEndpoint.Path;

    /// <summary>Путь регистрации.</summary>
    public const string RegisterPath = PublicRegisterEndpoint.Path;

    /// <summary>Синтетический пароль аккаунта RunX в тестах: 21 байт.</summary>
    public const string Password = "correct-horse-battery";

    private readonly WebApplication _app;
    private readonly string _dataProtectionDirectory;

    private PublicApiTestApp(
        WebApplication app,
        Uri baseAddress,
        PublicApiOptions options,
        IdentityStores identity,
        InMemoryConsoleProfileSource consoles,
        FixedClock clock,
        string dataProtectionDirectory)
    {
        _app = app;
        _dataProtectionDirectory = dataProtectionDirectory;
        BaseAddress = baseAddress;
        Options = options;
        Identity = identity;
        Consoles = consoles;
        Clock = clock;
    }

    /// <summary>Адрес запущенного хоста.</summary>
    public Uri BaseAddress { get; }

    /// <summary>Нормализованные настройки, которые вернул <c>AddPublicApi</c>.</summary>
    public PublicApiOptions Options { get; }

    /// <summary>Хранилища Identity: аккаунты и хеши паролей.</summary>
    public IdentityStores Identity { get; }

    /// <summary>Источник профилей консолей панели.</summary>
    public InMemoryConsoleProfileSource Consoles { get; }

    /// <summary>Управляемые часы, по которым кеш статуса считает свежесть.</summary>
    public FixedClock Clock { get; }

    /// <summary>Сервисы приложения.</summary>
    public IServiceProvider Services => _app.Services;

    /// <summary>
    /// Запускает хост с именем сервера и источником сайта по умолчанию. Делегат <paramref name="configure"/>
    /// добавляет или переопределяет ключи конфигурации, <paramref name="configureServices"/>:
    /// сервисы после <c>AddPublicApi</c> (заменяет, например, активность игры).
    /// </summary>
    public static async Task<PublicApiTestApp> StartAsync(
        Action<IDictionary<string, string?>>? configure = null,
        Action<IServiceCollection>? configureServices = null,
        CapturingLoggerProvider? logs = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
            Args = [],
        });
        builder.Logging.ClearProviders();
        if (logs is not null)
        {
            builder.Logging.AddProvider(logs);
            builder.Logging.SetMinimumLevel(LogLevel.Trace);
        }

        // Убираем все источники конфигурации хоста: тест не должен зависеть от окружения машины.
        var configuration = (ConfigurationManager)builder.Configuration;
        configuration.Sources.Clear();
        var settings = new Dictionary<string, string?>
        {
            ["RunX:ServerHost"] = ServerHost,
            ["RunX:PublicSiteOrigin"] = SiteOrigin,
        };
        configure?.Invoke(settings);
        configuration.AddInMemoryCollection(settings);

        // Адрес задаётся после сбора конфигурации: UseUrls пишет ключ в неё же.
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        var clock = new FixedClock();
        builder.Services.AddAdmin(configuration);

        // Как в хосте: хранилища Identity общие для регистрации и чтения панелью.
        var identity = InMemoryIdentityStores.Create();
        var services = IdentityModule.CreateServices(identity, new IdentityOptions { PasswordIterations = IdentityOptions.MinPasswordIterations });
        builder.Services.AddSingleton(identity.Accounts);
        builder.Services.AddSingleton(identity.Passwords);
        builder.Services.AddSingleton(services.Registration);

        builder.Services.AddPublicApi(configuration);
        builder.Services.AddAdminLiveStores();
        builder.Services.AddSingleton<IAdminClock>(clock);
        configureServices?.Invoke(builder.Services);

        var dataProtectionDirectory = Path.Combine(Path.GetTempPath(), "runx-public-api-tests-" + Guid.NewGuid().ToString("N"));
        builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(dataProtectionDirectory));

        var app = builder.Build();
        app.UsePublicApi();
        app.UseAdmin();
        app.MapAdmin();
        app.MapPublicApi();
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses.Single()
            ?? throw new InvalidOperationException("Kestrel не сообщил адрес прослушивания.");
        var consoles = app.Services.GetRequiredService<IConsoleProfileSource>() as InMemoryConsoleProfileSource
            ?? throw new InvalidOperationException("Источник профилей консолей панели не временный.");
        return new PublicApiTestApp(app, new Uri(address), app.Services.GetRequiredService<PublicApiOptions>(), identity, consoles, clock, dataProtectionDirectory);
    }

    /// <summary>Клиент без cookie и без автоматических перенаправлений: как сценарий страницы сайта.</summary>
    public HttpClient CreateClient() => new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        BaseAddress = BaseAddress,
    };

    /// <summary>Запрос без тела к серверу RunX по его имени (или по заданному имени).</summary>
    public static HttpRequestMessage Request(HttpMethod method, string path, string? host = ServerHost)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Host = host;
        return request;
    }

    /// <summary>Запрос с телом JSON к серверу RunX по его имени.</summary>
    public static HttpRequestMessage Json(HttpMethod method, string path, string json, string? host = ServerHost)
    {
        var request = new HttpRequestMessage(method, path) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
        request.Headers.Host = host;
        return request;
    }

    /// <summary>Добавляет заголовок запроса и возвращает тот же запрос.</summary>
    public static HttpRequestMessage Header(HttpRequestMessage request, string name, string value)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Headers.Add(name, value);
        return request;
    }

    /// <summary>Читает тело ответа как JSON.</summary>
    public static async Task<System.Text.Json.JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    /// <summary>Добавляет профиль консоли с отметкой последнего обращения.</summary>
    public void AddConsole(DateTimeOffset? lastSeenAt) =>
        Consoles.Add(new ConsoleProfileEntry(null, Clock.UtcNow.AddDays(-1), lastSeenAt));

    /// <summary>Регистрирует аккаунт RunX напрямую через Identity (без публичного маршрута).</summary>
    public async Task<RunX.Identity.Domain.Account> AddAccountAsync(string nickname)
    {
        var result = await Services.GetRequiredService<RegistrationService>().RegisterAsync(nickname, Password, CancellationToken.None);
        Assert.True(result.IsSuccess, $"Регистрация аккаунта RunX не прошла: {result.Error}.");
        return result.Value;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
        if (Directory.Exists(_dataProtectionDirectory))
        {
            Directory.Delete(_dataProtectionDirectory, recursive: true);
        }
    }
}
