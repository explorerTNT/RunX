using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using RunX.Npln.Adapters.Content;

namespace RunX.NplnTests.Content;

/// <summary>Подключение группы Content к тестовому серверу. Своих настроек у группы нет.</summary>
internal static class ContentSetup
{
    public static void Services(IServiceCollection services) => services.AddContentNpln(new ConfigurationBuilder().Build());

    public static void App(WebApplication app) => app.MapContentNpln(0);
}
