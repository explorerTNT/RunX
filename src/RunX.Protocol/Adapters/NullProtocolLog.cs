using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Журнал, который отбрасывает все записи.
/// </summary>
public sealed class NullProtocolLog : IProtocolLog
{
    /// <inheritdoc />
    public void Write(ProtocolLogLevel level, string message)
    {
        // Записи отбрасываются.
    }
}
