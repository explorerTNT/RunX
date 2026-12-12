namespace RunX.Protocol.Domain;

/// <summary>
/// Транспорт, поверх которого работает PRUDP.
/// </summary>
public enum TransportKind
{
    /// <summary>UDP.</summary>
    Udp = 0,

    /// <summary>TCP.</summary>
    Tcp = 1,

    /// <summary>WebSocket.</summary>
    WebSocket = 2,
}
