namespace RunX.Protocol.Domain;

/// <summary>
/// Состояние соединения. Переходы идут только вперёд: рукопожатие, затем установленное
/// соединение, затем закрытое.
/// </summary>
public enum NexConnectionState
{
    /// <summary>Рукопожатие PRUDP не завершено: CONNECT ещё не принят.</summary>
    Handshaking = 0,

    /// <summary>Рукопожатие завершено, данные обрабатываются.</summary>
    Connected = 1,

    /// <summary>Соединение закрыто, пакеты не обрабатываются.</summary>
    Closed = 2,
}
