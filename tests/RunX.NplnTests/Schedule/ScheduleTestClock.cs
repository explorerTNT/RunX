namespace RunX.NplnTests.Schedule;

/// <summary>Часы теста: время подвигается вручную, а таймер срабатывает только по команде теста.</summary>
public sealed class ScheduleTestClock(DateTimeOffset start) : TimeProvider
{
    private long _ticks = start.UtcTicks;

    /// <summary>Запуск таймера, созданного проверяемым кодом.</summary>
    public Action? Tick { get; private set; }

    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _ticks), TimeSpan.Zero);

    public void Advance(TimeSpan by) => Interlocked.Add(ref _ticks, by.Ticks);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Tick = () => callback(state!);
        return new ScheduleTestTimer();
    }
}
