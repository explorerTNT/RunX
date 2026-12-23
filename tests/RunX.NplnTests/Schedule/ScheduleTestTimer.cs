namespace RunX.NplnTests.Schedule;

/// <summary>Таймер, который никогда не срабатывает сам: тест запускает его через часы.</summary>
public sealed class ScheduleTestTimer : ITimer
{
    public bool Change(TimeSpan dueTime, TimeSpan period) => true;

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
