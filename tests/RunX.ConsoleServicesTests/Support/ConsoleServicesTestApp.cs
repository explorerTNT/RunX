using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RunX.Admin;
using RunX.ConsoleServices;

namespace RunX.ConsoleServicesTests.Support;

/// <summary>
/// Запущенные службы консоли для сквозных проверок: настоящий Kestrel на свободном порту,
/// конфигурация только из памяти (чужие переменные окружения не влияют), ключ подписи
/// во временном каталоге, чтобы тесты ничего не писали в домашний каталог. Заголовок Host
/// в запросах задаёт тест: консоль обращается к серверу RunX с именами Nintendo.
/// </summary>
internal sealed class ConsoleServicesTestApp : IAsyncDisposable
{
    /// <summary>Имя сервера dauth.</summary>
    public const string DauthHost = "dauth-lp1.ndas.srv.nintendo.net";

    /// <summary>Имя сервера наборов ключей dauth.</summary>
    public const string DcertHost = "dcert-lp1.ndas.srv.nintendo.net";

    /// <summary>Имя сервера наборов ключей aauth.</summary>
    public const string AcertHost = "acert-lp1.ndas.srv.nintendo.net";

    /// <summary>Имя сервера aauth до прошивки 20.0.0.</summary>
    public const string AauthHost = "aauth-lp1.ndas.srv.nintendo.net";

    /// <summary>Имя сервера aauth с прошивки 20.0.0.</summary>
    public const string AauthHacHost = "aauth.hac.lp1.ndas.srv.nintendo.net";

    /// <summary>Имя сервера dragons.</summary>
    public const string DragonsHost = "dragons.hac.lp1.dragons.nintendo.net";

    /// <summary>Имя сервера аккаунтов консоли для системного модуля аккаунта.</summary>
    public const string BaasHost = "m-lp1.baas.nintendo.com";

    /// <summary>Имя сервера аккаунтов консоли для модуля друзей.</summary>
    public const string BaasFriendsHost = "e0d67c509fb203858ebcb2fe3f88c2aa.baas.nintendo.com";

    /// <summary>Имя сервера изображений BaaS.</summary>
    public const string CdnImageHost = "cdn-image-e0d67c509fb203858ebcb2fe3f88c2aa.baas.nintendo.com";

    /// <summary>Имя сервера аккаунтов.</summary>
    public const string AccountsHost = "accounts.nintendo.com";

    /// <summary>Имя API сервера аккаунтов.</summary>
    public const string ApiAccountsHost = "api.accounts.nintendo.com";

    /// <summary>Имя сервера проверки членства.</summary>
    public const string MembershipHost = "capi.lp1.op2.nintendo.net";

    /// <summary>Имя сервера виртуальных игровых карт.</summary>
    public const string VermillionHost = "gw.hac.lp1.vermillion.srv.nintendo.net";

    /// <summary>Имя сервера тем новостей.</summary>
    public const string NewsHost = "bcat-topics-lp1.cdn.nintendo.net";

    /// <summary>Имя веб-приложения Nintendo Switch Online.</summary>
    public const string NsoHost = "lp1.nso.nintendo.net";

    /// <summary>Имя сервера канала уведомлений магазина.</summary>
    public const string SavannaHost = "hac.lp1.savanna.srv.nintendo.net";

    /// <summary>Поле формы с маркером защиты от подделки запроса.</summary>
    public const string AntiforgeryField = "__RequestVerificationToken";

    private readonly WebApplication _app;
    private readonly TemporaryDirectory? _ownedDirectory;

    private ConsoleServicesTestApp(
        WebApplication app,
        Uri baseAddress,
        ConsoleServicesOptions options,
        ConsoleServicesTestSettings settings,
        TemporaryDirectory? ownedDirectory)
    {
        _app = app;
        _ownedDirectory = ownedDirectory;
        BaseAddress = baseAddress;
        Options = options;
        Settings = settings;
    }

    /// <summary>Адрес запущенного хоста.</summary>
    public Uri BaseAddress { get; }

    /// <summary>Нормализованные настройки, которые вернул <c>AddConsoleServices</c>.</summary>
    public ConsoleServicesOptions Options { get; }

    /// <summary>Настройки, с которыми запущен хост.</summary>
    public ConsoleServicesTestSettings Settings { get; }

    /// <summary>Собранные записи журнала всех категорий; пусто, если журнал не собирался.</summary>
    public IReadOnlyList<LogRecord> Logs => Settings.Logs?.Records ?? [];

    /// <summary>Сервисы приложения.</summary>
    public IServiceProvider Services => _app.Services;

    /// <summary>
    /// Создаёт построитель хоста с очищенной конфигурацией, без запуска. Путь к ключу
    /// задаётся настройками: у построителя нет временного каталога.
    /// </summary>
    public static WebApplicationBuilder CreateBuilder(ConsoleServicesTestSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = settings.EnvironmentName,
            Args = [],
        });
        builder.Logging.ClearProviders();
        if (settings.Logs is { } logs)
        {
            builder.Logging.AddProvider(logs);
            builder.Logging.SetMinimumLevel(LogLevel.Trace);
        }

        // Убираем все источники конфигурации хоста: тест не должен зависеть от окружения машины.
        var configuration = (ConfigurationManager)builder.Configuration;
        configuration.Sources.Clear();
        var values = new Dictionary<string, string?>();
        if (settings.KeyPath is { } keyPath)
        {
            values["ConsoleServices:KeyPath"] = keyPath;
        }

        // Мост включается адресом сервера RunX; страница моста открыта на адресе, разрешённом браузером консоли.
        if (settings.BrowserBridgeOrigin is { } bridgeOrigin)
        {
            values["ConsoleServices:BrowserBridgeOrigin"] = bridgeOrigin;
            values["ConsoleServices:BrowserBridgePageOrigins:0"] = ConsoleLoginBridgeTests.PageOrigin;
        }

        if (settings.MembershipActive is { } membershipActive)
        {
            values["ConsoleServices:MembershipActive"] = membershipActive ? "true" : "false";
        }

        configuration.AddInMemoryCollection(values);

        // Адрес задаётся после сбора конфигурации: UseUrls пишет ключ в неё же.
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        return builder;
    }

    /// <summary>
    /// Запускает службы консоли. Без настроек: Production с ключом во временном каталоге.
    /// Необязательный делегат добавляет сервисы после <c>AddConsoleServices</c>.
    /// </summary>
    public static async Task<ConsoleServicesTestApp> StartAsync(
        ConsoleServicesTestSettings? settings = null,
        Action<IServiceCollection>? configureServices = null)
    {
        var effective = settings ?? new ConsoleServicesTestSettings();
        TemporaryDirectory? ownedDirectory = null;
        if (!effective.WithoutKeyPath && effective.KeyPath is null)
        {
            ownedDirectory = new TemporaryDirectory();
            effective = effective with { KeyPath = ownedDirectory.File("rsa.pem") };
        }

        try
        {
            var builder = CreateBuilder(effective);
            var options = builder.Services.AddConsoleServices(builder.Configuration);

            // Как в хосте: политика скорости объявлена панелью, страницы входа ограничены ею.
            builder.Services.AddRateLimiter(limiter =>
            {
                limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                limiter.OnRejected = AdminRateLimit.OnRejected;
                limiter.AddPolicy(
                    AdminRateLimit.PolicyName,
                    AdminRateLimit.CreatePartitioner(new AdminOptions { PageRequestsPerMinute = effective.PageRequestsPerMinute }));
            });
            configureServices?.Invoke(builder.Services);

            var app = builder.Build();
            app.UseConsoleServices();
            app.UseRateLimiter();
            app.MapConsoleServices();
            await app.StartAsync();

            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses.Single()
                ?? throw new InvalidOperationException("Kestrel не сообщил адрес прослушивания.");
            return new ConsoleServicesTestApp(app, new Uri(address), options, effective, ownedDirectory);
        }
        catch
        {
            ownedDirectory?.Dispose();
            throw;
        }
    }

    /// <summary>Клиент без cookie и без автоматических перенаправлений.</summary>
    public HttpClient CreateClient() => new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        BaseAddress = BaseAddress,
    };

    /// <summary>Клиент страницы входа: с банкой cookie (маркер защиты от подделки запроса) и без автоматических перенаправлений.</summary>
    public HttpClient CreateBrowserClient() => new(new HttpClientHandler
    {
        CookieContainer = new CookieContainer(),
        AllowAutoRedirect = false,
        UseCookies = true,
    })
    {
        BaseAddress = BaseAddress,
    };

    /// <summary>Останавливает хост и ждёт, пока все записи журнала по запросам будут записаны.</summary>
    public Task StopAsync() => _app.StopAsync();

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        try
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
        finally
        {
            _ownedDirectory?.Dispose();
        }
    }
}
