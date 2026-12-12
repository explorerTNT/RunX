using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Фоновый обход соединений сервера по интервалу обслуживания: таймауты, ретрансмиссия
/// и серверный PING. Ошибка обслуживания одного соединения журналируется и не мешает остальным.
/// </summary>
internal sealed class MaintenanceLoop
{
    private readonly ConnectionRegistry _registry;
    private readonly IProtocolClock _clock;
    private readonly IProtocolLog _log;
    private readonly TimeSpan _interval;

    /// <summary>Создаёт обход по интервалу обслуживания из настроек сервера.</summary>
    public MaintenanceLoop(ConnectionRegistry registry, NexServerOptions options, IProtocolClock clock, IProtocolLog log)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(log);

        _registry = registry;
        _clock = clock;
        _log = log;
        _interval = options.MaintenanceInterval;
    }

    /// <summary>Обходит соединения по интервалу, пока не будет запрошена отмена.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await _clock.DelayAsync(_interval, cancellationToken);
                var now = _clock.Now;

                foreach (var connection in _registry.Snapshot())
                {
                    try
                    {
                        await connection.CheckTimersAsync(now);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        _log.Write(
                            ProtocolLogLevel.Error,
                            $"Ошибка обслуживания соединения {connection.Id}: {ex.GetType().Name}.");
                    }
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Сервер останавливается: обход заканчивается.
        }
    }
}
