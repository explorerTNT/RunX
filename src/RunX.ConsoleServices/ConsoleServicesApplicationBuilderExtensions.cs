using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace RunX.ConsoleServices;

/// <summary>Подключение служб консоли в конвейер приложения после <c>Build()</c>.</summary>
public static class ConsoleServicesApplicationBuilderExtensions
{
    /// <summary>
    /// Добавляет обработку межсайтовых запросов для моста входа в браузере консоли: страница входа
    /// открыта по другому адресу, чем сервер RunX. Вызывается до <c>MapConsoleServices()</c>.
    /// При выключенном мосте конвейер не меняется.
    /// </summary>
    public static IApplicationBuilder UseConsoleServices(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var options = app.ApplicationServices.GetRequiredService<ConsoleServicesOptions>();
        return options.BrowserBridgeOrigin is null ? app : app.UseCors(ConsoleServicesOptions.BrowserBridgeCorsPolicy);
    }
}
