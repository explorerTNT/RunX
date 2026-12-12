namespace RunX.Protocol.Domain;

/// <summary>
/// Флаги пакета PRUDP. В линии занимают биты 4-15 слова типа и флагов.
/// </summary>
[Flags]
public enum PrudpFlags : ushort
{
    /// <summary>Флаги не установлены.</summary>
    None = 0,

    /// <summary>Подтверждение.</summary>
    Ack = 0x001,

    /// <summary>Надёжная доставка.</summary>
    Reliable = 0x002,

    /// <summary>Требуется подтверждение.</summary>
    NeedAck = 0x004,

    /// <summary>Пакет содержит поле размера.</summary>
    HasSize = 0x008,

    /// <summary>Сводное подтверждение.</summary>
    MultiAck = 0x200,
}
