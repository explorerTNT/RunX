using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RunX.SystemServices;

namespace RunX.SystemServicesTests.Support;

/// <summary>
/// Хост модуля системных служб с подменяемыми часами. Источники конфигурации очищаются,
/// чтобы проверка не зависела от окружения машины.
/// </summary>
internal sealed class ConnectionTestApp : IAsyncDisposable
{
    /// <summary>Время, которое хост отдаёт как время сервера.</summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 15, 14, 30, 0, TimeSpan.Zero);

    private readonly WebApplication _app;

    private ConnectionTestApp(WebApplication app, Uri baseAddress)
    {
        _app = app;
        BaseAddress = baseAddress;
    }

    public Uri BaseAddress { get; }

    public static long NowMilliseconds => Now.ToUnixTimeMilliseconds();

    public static async Task<ConnectionTestApp> StartAsync(bool trustForwardedHeaders = false)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
            Args = [],
        });
        builder.Logging.ClearProviders();
        var configuration = (ConfigurationManager)builder.Configuration;
        configuration.Sources.Clear();
        // Пустой источник нужен, чтобы хост мог записать адрес прослушивания в конфигурацию.
        configuration.AddInMemoryCollection();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSystemServices(new FixedTimeProvider(Now));
        if (trustForwardedHeaders)
        {
            // Как в хосте за обратным прокси: адрес клиента берётся из заголовка X-Forwarded-For.
            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();
            });
        }

        var app = builder.Build();
        if (trustForwardedHeaders)
        {
            app.UseForwardedHeaders();
        }
        app.MapSystemServices();
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses.Single()
            ?? throw new InvalidOperationException("Kestrel не сообщил адрес прослушивания.");
        return new ConnectionTestApp(app, new Uri(address));
    }

    public HttpClient CreateClient() => new() { BaseAddress = BaseAddress };

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
