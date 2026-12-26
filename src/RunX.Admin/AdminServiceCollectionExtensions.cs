using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using RunX.Admin.Adapters;
using RunX.Admin.Adapters.Consoles;
using RunX.Admin.Adapters.Memory;
using RunX.Admin.Adapters.Security;
using RunX.Admin.DomainServices;
using RunX.Admin.Ports;

namespace RunX.Admin;

/// <summary>
/// Подключение панели администратора: сервисы, настройки, аутентификация и порты.
/// Вызывается один раз до <c>Build()</c>, затем <see cref="AdminApplicationBuilderExtensions.UseAdmin"/>
/// и <see cref="AdminEndpointRouteBuilderExtensions.MapAdmin"/>.
/// </summary>
public static class AdminServiceCollectionExtensions
{
    /// <summary>
    /// Регистрирует панель и возвращает проверенные настройки. По умолчанию работают временные
    /// хранилища в памяти процесса: демо-режим заполняет их вымышленными данными. Хост, которому
    /// нужны настоящие данные, после регистрации модулей вызывает
    /// <see cref="AdminStoreServiceCollectionExtensions.AddAdminLiveStores"/>: аккаунты RunX
    /// начинают читаться из Identity, а порты остаются прежними.
    /// </summary>
    public static AdminOptions AddAdmin(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var hasher = new Pbkdf2PasswordHasher();
        var bound = configuration.GetSection(AdminOptions.SectionName).Get<AdminOptions>() ?? new AdminOptions();
        var options = AdminOptionsValidation.NormalizeAndValidate(bound, hasher);

        var accounts = new InMemoryAccountStore();
        var devices = new InMemoryDeviceStore();
        var sessions = new InMemorySessionStore();
        var rooms = new InMemoryRoomStore();
        var consoles = new InMemoryConsoleProfileSource();
        var audit = new InMemoryAuditLog();
        var clock = new SystemAdminClock();
        var startedAt = clock.UtcNow;
        var profiles = new ConsoleProfileStore(consoles, accounts);

        if (options.DemoMode)
        {
            DemoDataSeeder.SeedAsync(accounts, devices, sessions, rooms, consoles, audit, startedAt, CancellationToken.None)
                .GetAwaiter()
                .GetResult();
        }

        services.AddSingleton(options);
        services.AddSingleton(Options.Create(options));
        services.AddSingleton<IPasswordHasher>(hasher);
        services.AddSingleton<IAdminClock>(clock);
        services.AddHostedService<AdminStartupNotice>();

        // Временные хранилища в памяти: один экземпляр на процесс, потокобезопасны.
        services.AddSingleton<IAccountStore>(accounts);
        services.AddSingleton<IDeviceStore>(devices);
        services.AddSingleton<ISessionStore>(sessions);
        services.AddSingleton<IRoomStore>(rooms);
        services.AddSingleton<IConsoleProfileSource>(consoles);
        services.AddSingleton<IConsoleProfiles>(profiles);
        services.AddSingleton<IAuditLog>(audit);
        services.AddSingleton<IServerStatus>(new InMemoryServerStatus(accounts, devices, sessions, rooms, profiles, startedAt, clock));
        services.AddSingleton<IAccountEditing>(AccountEditing.Enabled);
        services.TryAddSingleton<ISettingsView, InMemorySettingsView>();
        // Активность игры считает сервер NPLN, пока хост его не подключил: нули.
        services.TryAddSingleton<IGameActivity, NoGameActivity>();

        // Коды привязки консоли выдаёт служба консоли, когда она подключена; без неё страница панели объясняет причину.
        services.TryAddSingleton<IConsoleLinkCodes, UnavailableConsoleLinkCodes>();

        services.AddSingleton<IAccountQueries, AccountQueries>();
        services.AddSingleton<IAccountCommands, AccountCommands>();
        services.AddSingleton<IDeviceCommands, DeviceCommands>();
        services.AddSingleton<ISessionCommands, SessionCommands>();
        services.AddSingleton<IRoomCommands, RoomCommands>();

        AddRazorPages(services);
        AddAntiforgery(services);
        AddAuthentication(services, options);
        AddAuthorization(services);
        AddRateLimiting(services, options);
        return options;
    }

    // Cookie панели выдаются на корневой путь: страницы доступны по адресу в любом регистре
    // (/admin и /Admin), а путь cookie браузер сравнивает с путём запроса с учётом регистра.
    private const string CookiePath = "/";

    private static void AddRazorPages(IServiceCollection services)
    {
        // Кириллица остаётся кириллицей в исходнике страницы: кодируются только опасные символы.
        services.AddSingleton(HtmlEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic, UnicodeRanges.GeneralPunctuation));

        var builder = services.AddRazorPages(pages =>
        {
            // Все страницы панели требуют входа; страница входа снимает требование атрибутом.
            pages.Conventions.AuthorizeFolder(AdminAuthorization.PagesFolder, AdminAuthorization.PolicyName);
        });

        var assembly = typeof(AdminServiceCollectionExtensions).Assembly;
        var partManager = builder.PartManager;

        // Консолидированная фабрика отдаёт и обычную часть, и часть со скомпилированными
        // страницами; она же записана в атрибут сборки. Хост на Microsoft.NET.Sdk.Web
        // находит обе части сам, иной хост (например, тестовый) нет, поэтому регистрируем
        // явно и не зависим от способа обнаружения.
        foreach (var part in new ConsolidatedAssemblyApplicationPartFactory().GetApplicationParts(assembly))
        {
            var alreadyPresent = partManager.ApplicationParts.Any(existing =>
                existing.GetType() == part.GetType() && existing.Name == part.Name);
            if (!alreadyPresent)
            {
                partManager.ApplicationParts.Add(part);
            }
        }

        services.Configure<CookieTempDataProviderOptions>(temp =>
        {
            temp.Cookie.Name = AdminAuthentication.TempDataCookieName;
            temp.Cookie.Path = CookiePath;
            temp.Cookie.HttpOnly = true;
            temp.Cookie.SameSite = SameSiteMode.Strict;
            temp.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            temp.Cookie.IsEssential = true;
        });
    }

    private static void AddAntiforgery(IServiceCollection services)
    {
        services.AddAntiforgery(antiforgery =>
        {
            antiforgery.Cookie.Name = AdminAuthentication.AntiforgeryCookieName;
            antiforgery.Cookie.Path = CookiePath;
            antiforgery.Cookie.HttpOnly = true;
            antiforgery.Cookie.SameSite = SameSiteMode.Strict;
            antiforgery.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            antiforgery.Cookie.IsEssential = true;
        });
    }

    private static void AddAuthentication(IServiceCollection services, AdminOptions options)
    {
        services
            .AddAuthentication(AdminAuthentication.Scheme)
            .AddCookie(AdminAuthentication.Scheme, cookie =>
            {
                cookie.Cookie.Name = AdminAuthentication.CookieName;
                cookie.Cookie.Path = CookiePath;
                cookie.Cookie.HttpOnly = true;
                cookie.Cookie.SameSite = SameSiteMode.Strict;
                cookie.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                cookie.Cookie.IsEssential = true;
                cookie.LoginPath = AdminAuthentication.LoginPath;
                cookie.LogoutPath = AdminAuthentication.LogoutPath;
                cookie.ExpireTimeSpan = options.SessionLifetime;
                cookie.SlidingExpiration = false;
                cookie.EventsType = typeof(AdminCookieEvents);
            });
        services.AddScoped<AdminCookieEvents>();
    }

    private static void AddAuthorization(IServiceCollection services)
    {
        services
            .AddAuthorizationBuilder()
            .AddPolicy(AdminAuthorization.PolicyName, policy =>
                policy.RequireAuthenticatedUser().RequireRole(AdminAuthentication.RoleValue));
    }

    private static void AddRateLimiting(IServiceCollection services, AdminOptions options)
    {
        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(AdminRateLimit.PolicyName, AdminRateLimit.CreatePartitioner(options));
            limiter.OnRejected = AdminRateLimit.OnRejected;
        });
    }
}
