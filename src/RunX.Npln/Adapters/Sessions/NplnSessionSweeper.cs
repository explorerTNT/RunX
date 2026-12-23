using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RunX.Npln.Domain.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Уборка того, что умирает само: комната, которую хост перестал синхронизировать,
/// пустой пул подбора, участники, так и не подключившиеся, и старые билеты.
/// Останавливается вместе с хостом.
/// </summary>
public sealed class NplnSessionSweeper(NplnSessionRunner runner, NplnSessionsOptions options, TimeProvider clock, ILogger<NplnSessionSweeper> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.SweepInterval <= TimeSpan.Zero)
        {
            return;
        }

        using var timer = new PeriodicTimer(options.SweepInterval, clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                try
                {
                    var removed = await runner.RunAsync(state => state.Expire()).ConfigureAwait(false);
                    if (removed > 0)
                    {
                        logger.LogInformation("Уборка сессий: удалено комнат {Rooms}", removed);
                    }
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(exception, "Уборка сессий не удалась");
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
