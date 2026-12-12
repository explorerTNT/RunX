using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestDoubles;

/// <summary>
/// Управляемые часы: время сдвигается вручную, а отложенные задачи завершаются, когда
/// их срок наступил. Отмена снимает ожидание, не трогая остальные задачи.
/// </summary>
internal sealed class ManualClock : IProtocolClock
{
    /// <summary>Начальное календарное время: синтетическая дата, к реальным событиям не привязана.</summary>
    public static readonly DateTimeOffset StartUtcNow = new(2031, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private readonly object _gate = new();
    private readonly List<(TimeSpan Due, TaskCompletionSource Completion)> _delays = [];
    private TaskCompletionSource _registration = CreateSignal();
    private TimeSpan _now = TimeSpan.FromSeconds(1000);
    private DateTimeOffset _utcNow = StartUtcNow;

    /// <inheritdoc />
    public TimeSpan Now
    {
        get
        {
            lock (_gate)
            {
                return _now;
            }
        }
    }

    /// <inheritdoc />
    public DateTimeOffset UtcNow
    {
        get
        {
            lock (_gate)
            {
                return _utcNow;
            }
        }
    }

    /// <summary>Есть ли незавершённое ожидание.</summary>
    public bool HasPendingDelay
    {
        get
        {
            lock (_gate)
            {
                return _delays.Count > 0;
            }
        }
    }

    /// <summary>Завершается при следующей регистрации ожидания.</summary>
    public Task NextRegistration
    {
        get
        {
            lock (_gate)
            {
                return _registration.Task;
            }
        }
    }

    /// <inheritdoc />
    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            var previous = _registration;
            _registration = CreateSignal();
            previous.TrySetResult();

            if (delay <= TimeSpan.Zero)
            {
                completion.TrySetResult();
            }
            else
            {
                _delays.Add((_now + delay, completion));
            }
        }

        return completion.Task.WaitAsync(cancellationToken);
    }

    /// <summary>
    /// Сдвигает время вперёд и завершает ожидания, срок которых наступил. Календарное время
    /// сдвигается на ту же величину.
    /// </summary>
    public void Advance(TimeSpan delta)
    {
        List<TaskCompletionSource> due = [];
        lock (_gate)
        {
            _now += delta;
            _utcNow += delta;
            for (var index = _delays.Count - 1; index >= 0; index--)
            {
                if (_delays[index].Due <= _now)
                {
                    due.Add(_delays[index].Completion);
                    _delays.RemoveAt(index);
                }
            }
        }

        foreach (var completion in due)
        {
            completion.TrySetResult();
        }
    }

    private static TaskCompletionSource CreateSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
