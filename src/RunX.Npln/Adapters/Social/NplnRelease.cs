namespace RunX.Npln.Adapters;

/// <summary>Ссылка на состояние, которая снимается освобождением.</summary>
internal sealed class NplnRelease(Action release) : IDisposable
{
    /// <inheritdoc />
    public void Dispose() => release();
}
