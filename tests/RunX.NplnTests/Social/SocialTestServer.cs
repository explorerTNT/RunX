using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using RunX.Npln.Adapters;

namespace RunX.NplnTests.Social;

/// <summary>Запуск тестового сервера с социальными службами.</summary>
public static class SocialTestServer
{
    /// <summary>Сервер с социальными службами, справочником друзей теста и, если нужно, укороченными таймерами.</summary>
    public static async Task<SocialTestContext> StartAsync(Action<SocialOptions>? tune = null)
    {
        var directory = new SocialTestDirectory();
        var options = new SocialOptions();
        tune?.Invoke(options);
        var server = await NplnTestServer.StartAsync(
            services =>
            {
                services.AddSocialNpln(options);
                services.AddSingleton<RunX.Npln.Ports.INplnPlayerDirectory>(directory);
            },
            app => app.MapSocialNpln(0));
        return new SocialTestContext(server, directory);
    }
}
