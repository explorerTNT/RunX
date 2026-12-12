namespace RunX.Protocol.Domain;

/// <summary>
/// Тип пакета PRUDP. В линии занимает младшие четыре бита слова типа и флагов.
/// Неизвестные значения сохраняются как есть.
/// </summary>
public enum PrudpPacketType : byte
{
    /// <summary>Начало соединения (synchronize).</summary>
    Syn = 0,

    /// <summary>Установление соединения.</summary>
    Connect = 1,

    /// <summary>Полезные данные.</summary>
    Data = 2,

    /// <summary>Разрыв соединения.</summary>
    Disconnect = 3,

    /// <summary>Ping.</summary>
    Ping = 4,
}
