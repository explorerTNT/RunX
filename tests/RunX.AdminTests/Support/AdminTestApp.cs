using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RunX.Admin;
using RunX.Admin.Adapters.Security;

namespace RunX.AdminTests.Support;

/// <summary>
/// Запущенная панель для сквозных проверок: настоящий Kestrel на свободном порту,
/// конфигурация только из памяти (чужие переменные окружения не влияют), ключи
/// защиты данных во временном каталоге, чтобы тесты ничего не писали в домашний каталог.
/// </summary>
internal sealed partial class AdminTestApp : IAsyncDisposable
{
    /// <summary>Имя администратора в тестовой конфигурации.</summary>
    public const string AdminName = "tester";

    /// <summary>Правильный пароль администратора (синтетический).</summary>
    public const string AdminPassword = "correct-horse-battery";

    /// <summary>Неправильный пароль (синтетический).</summary>
    public const string WrongPassword = "wrong-password-123";

    /// <summary>Поле формы с маркером antiforgery.</summary>
    public const string AntiforgeryField = "__RequestVerificationToken";

    private readonly WebApplication _app;
    private readonly string _dataProtectionDirectory;

    private AdminTestApp(WebApplication app, Uri baseAddress, string dataProtectionDirectory, AdminOptions options, string passwordHash)
    {
        _app = app;
        _dataProtectionDirectory = dataProtectionDirectory;
        BaseAddress = baseAddress;
        Options = options;
        AdminPasswordHash = passwordHash;
    }

    /// <summary>Адрес запущенного хоста.</summary>
    public Uri BaseAddress { get; }

    /// <summary>Проверенные настройки, которые вернул <c>AddAdmin</c>.</summary>
    public AdminOptions Options { get; }

    /// <summary>Хеш пароля администратора из тестовой конфигурации: его не должно быть на страницах.</summary>
    public string AdminPasswordHash { get; }

    /// <summary>Сервисы приложения, чтобы тест мог заглянуть во временное хранилище.</summary>
    public IServiceProvider Services => _app.Services;

    /// <summary>
    /// Запускает панель с администратором по умолчанию или без него. Необязательный делегат
    /// добавляет ключи конфигурации после стандартных и может их переопределить.
    /// </summary>
    public static async Task<AdminTestApp> StartAsync(
        bool demoMode = true,
        bool withAdministrator = true,
        Action<IDictionary<string, string?>>? configure = null,
        Action<IServiceCollection>? configureServices = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
            Args = [],
        });
        builder.Logging.ClearProviders();

        // Убираем все источники конфигурации хоста: тест не должен зависеть от окружения машины.
        var configuration = (ConfigurationManager)builder.Configuration;
        configuration.Sources.Clear();
        var passwordHash = new Pbkdf2PasswordHasher().Hash(AdminPassword);
        var settings = new Dictionary<string, string?>
        {
            ["Admin:DemoMode"] = demoMode ? "true" : "false",
        };
        if (withAdministrator)
        {
            settings["Admin:Administrators:0:Name"] = AdminName;
            settings["Admin:Administrators:0:PasswordHash"] = passwordHash;
        }

        configure?.Invoke(settings);
        configuration.AddInMemoryCollection(settings);

        // Адрес задаётся после сбора конфигурации: UseUrls пишет ключ в неё же.
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        var options = builder.Services.AddAdmin(configuration);
        configureServices?.Invoke(builder.Services);

        var dataProtectionDirectory = Path.Combine(Path.GetTempPath(), "runx-admin-tests-" + Guid.NewGuid().ToString("N"));
        builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(dataProtectionDirectory));

        var app = builder.Build();
        app.UseAdmin();
        app.MapAdmin();
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses.Single()
            ?? throw new InvalidOperationException("Kestrel не сообщил адрес прослушивания.");
        return new AdminTestApp(app, new Uri(address), dataProtectionDirectory, options, passwordHash);
    }

    /// <summary>Клиент с собственной банкой cookie и без автоматических перенаправлений.</summary>
    public HttpClient CreateClient() => new(new HttpClientHandler
    {
        CookieContainer = new CookieContainer(),
        AllowAutoRedirect = false,
        UseCookies = true,
    })
    {
        BaseAddress = BaseAddress,
    };

    /// <summary>Выполняет вход и возвращает ответ на POST формы входа.</summary>
    public static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string password = AdminPassword, string name = AdminName, string returnUrl = "")
    {
        var page = await client.GetStringAsync("/admin/login");
        return await client.PostAsync(
            "/admin/login",
            Form((AntiforgeryField, ReadAntiforgeryToken(page)), ("name", name), ("password", password), ("returnUrl", returnUrl)));
    }

    /// <summary>Отправляет POST с маркером со страницы или без него, если <paramref name="includeToken"/> равен false.</summary>
    public static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string requestUri,
        string tokenPageUri,
        bool includeToken = true,
        params (string Key, string Value)[] fields)
    {
        var form = new List<KeyValuePair<string, string>>(fields.Select(field => new KeyValuePair<string, string>(field.Key, field.Value)));
        if (includeToken)
        {
            var page = await client.GetStringAsync(tokenPageUri);
            form.Add(new KeyValuePair<string, string>(AntiforgeryField, ReadAntiforgeryToken(page)));
        }

        return await client.PostAsync(requestUri, new FormUrlEncodedContent(form));
    }

    /// <summary>Извлекает значение скрытого поля маркера из HTML страницы.</summary>
    public static string ReadAntiforgeryToken(string html)
    {
        var match = TokenPattern().Match(html);
        return match.Success
            ? match.Groups[1].Value
            : throw new InvalidOperationException("На странице нет маркера antiforgery.");
    }

    /// <summary>Читает тело ответа как строку.</summary>
    public static async Task<string> BodyAsync(HttpResponseMessage response) =>
        response.Content is null ? string.Empty : await response.Content.ReadAsStringAsync();

    private static FormUrlEncodedContent Form(params (string Key, string Value)[] fields) =>
        new(fields.Select(field => new KeyValuePair<string, string>(field.Key, field.Value)));

    [GeneratedRegex(@"name=""__RequestVerificationToken"" type=""hidden"" value=""([^""]+)""", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();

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
