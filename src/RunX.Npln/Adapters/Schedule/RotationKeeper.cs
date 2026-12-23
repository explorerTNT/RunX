using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Следит за тем, чтобы ротация не закончилась: строит её при запуске и продлевает заранее, до того как она
/// устареет. Устаревшее расписание игра отвергает с видимой ошибкой, поэтому продление идёт во время работы.
/// Таймер останавливается при остановке хоста.
/// </summary>
public sealed class RotationKeeper(
    IRotationStore store,
    RotationGenerator generator,
    IOptions<ScheduleOptions> options,
    TimeProvider clock,
    ILogger<RotationKeeper> logger) : IHostedService
{
    private readonly object _gate = new();

    private ITimer? _timer;

    /// <summary>Текущая ротация; строится при первом обращении, если её ещё нет.</summary>
    public Rotation? Current
    {
        get
        {
            var current = store.Current;
            return current is not null && IsFresh(current, clock.GetUtcNow()) ? current : EnsureFresh();
        }
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = Current;
        _timer?.Dispose();
        var interval = options.Value.CheckInterval;
        _timer = clock.CreateTimer(_ => RefreshSafely(), null, interval, interval);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _timer?.Dispose();
        _timer = null;
        return Task.CompletedTask;
    }

    /// <summary>Продлевает ротацию, если до её конца осталось меньше RenewAhead.</summary>
    public Rotation? EnsureFresh()
    {
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            var current = store.Current;
            if (current is not null && IsFresh(current, now))
            {
                return current;
            }

            var next = generator.Generate(now, options.Value.Horizon);
            var problems = RotationRules.Problems(next, now);
            if (problems.Count > 0)
            {
                // Построенный набор непригоден: это ошибка генератора, а не данных. Прежний набор остаётся:
                // он согласован, и игра отвергнет его как устаревший, а не рухнет.
                logger.LogError("Построенная ротация непригодна: замечаний {Count}, первое: {Problem}", problems.Count, problems[0]);
                return current;
            }

            store.Replace(next);
            logger.LogInformation(
                "Ротация {SetId}: слотов versus {Vs}, смен кооператива {Coop}, сезонов {Seasons}, до {ValidUntil}",
                next.SetId, next.Vs.Count, next.Coop.Count, next.Seasons.Count, next.ValidUntil);
            return next;
        }
    }

    private bool IsFresh(Rotation rotation, DateTimeOffset now) => rotation.ValidUntil - now >= options.Value.RenewAhead;

    private void RefreshSafely()
    {
        try
        {
            _ = EnsureFresh();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Продление ротации не удалось");
        }
    }
}
