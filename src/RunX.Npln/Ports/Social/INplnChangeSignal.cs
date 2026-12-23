namespace RunX.Npln.Ports;

/// <summary>Сигнал об изменении состояния, которого ждёт поток службы между сигналами удержания.</summary>
public interface INplnChangeSignal : IAsyncDisposable
{
    /// <summary>Ждёт изменения до истечения срока. true: изменение пришло, false: срок истёк.</summary>
    Task<bool> WaitAsync(TimeSpan timeout, TimeProvider clock, CancellationToken cancellationToken);
}
