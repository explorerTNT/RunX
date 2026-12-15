using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace RunX.Admin;

/// <summary>
/// Сообщения при запуске панели: включён ли демо-режим и настроены ли администраторы.
/// Регистрируется как размещённая служба, потому что при вызове <c>AddAdmin</c> журнала ещё нет.
/// В журнал попадают только факты и числа, без имён и хешей.
/// </summary>
public sealed class AdminStartupNotice(AdminOptions options, ILogger<AdminStartupNotice> logger) : IHostedService
{
    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        if (options.DemoMode)
        {
            logger.LogWarning("Панель администратора запущена в демо-режиме с вымышленными данными.");
        }

        if (options.Administrators.Length == 0)
        {
            logger.LogWarning("В конфигурации нет администраторов панели: вход невозможен, пока не задан Admin:Administrators.");
        }
        else
        {
            logger.LogInformation("Панель администратора готова, администраторов в конфигурации: {Count}.", options.Administrators.Length);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
