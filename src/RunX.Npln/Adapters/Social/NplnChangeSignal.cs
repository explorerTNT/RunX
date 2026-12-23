using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Многоразовый сигнал: поток службы ждёт его между сигналами удержания. Несколько изменений подряд
/// объединяются в одно пробуждение: поток всё равно перечитывает состояние целиком.
/// </summary>
internal sealed class NplnChangeSignal(Action? onDispose = null) : INplnChangeSignal
{
    private readonly object _gate = new();
    private TaskCompletionSource _next = NewCompletion();

    /// <summary>Отмечает изменение: текущее или следующее ожидание завершается сразу.</summary>
    public void Raise()
    {
        lock (_gate)
        {
            _next.TrySetResult();
        }
    }

    /// <inheritdoc />
    public async Task<bool> WaitAsync(TimeSpan timeout, TimeProvider clock, CancellationToken cancellationToken)
    {
        Task next;
        lock (_gate)
        {
            next = _next.Task;
        }

        try
        {
            await next.WaitAsync(timeout, clock, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return false;
        }

        lock (_gate)
        {
            if (_next.Task == next)
            {
                _next = NewCompletion();
            }
        }

        return true;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        onDispose?.Invoke();
        return ValueTask.CompletedTask;
    }

    private static TaskCompletionSource NewCompletion() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
