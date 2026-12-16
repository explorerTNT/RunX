using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices;

/// <summary>
/// Сообщения при запуске служб консоли: модуль готов, создан ли новый ключ подписи и не
/// временный ли он. Регистрируется как размещённая служба, потому что при вызове
/// <c>AddConsoleServices</c> журнала ещё нет. В журнал попадают только факты, без значений.
/// </summary>
public sealed class ConsoleServicesStartupNotice(
    ConsoleServicesOptions options,
    ITokenKeySource keySource,
    ILogger<ConsoleServicesStartupNotice> logger) : IHostedService
{
    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(keySource);
        ArgumentNullException.ThrowIfNull(logger);

        logger.LogInformation("Службы консоли запущены: подтверждение устройства, наборы ключей, токены приложений, лицензии, аккаунты для консоли.");

        if (options.KeyPath is null)
        {
            logger.LogWarning("Ключ подписи токенов консоли временный: создан в памяти и не сохранён, после перезапуска токены и наборы ключей сменятся. Задайте ConsoleServices:KeyPath.");
        }
        else if (keySource.CreatedNewKey)
        {
            logger.LogInformation("Создан новый ключ подписи токенов консоли и сохранён в файл.");
        }

        logger.LogInformation(
            "Аккаунты RunX для консоли, аккаунты устройства и коды авторизации хранятся в памяти процесса: "
            + "после перезапуска привязку аккаунта на консоли нужно повторить. Боевое хранилище появится в RunX.Infrastructure.");

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
