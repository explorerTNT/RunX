namespace RunX.Protocol.Domain;

/// <summary>
/// Пакет PRUDP-Lite. Lite не передаёт идентификатор сессии в линии (он неявно равен 0),
/// и только пакет CONNECT несёт подпись отправителя.
/// </summary>
public sealed class PrudpPacket
{
    /// <summary>Тип пакета.</summary>
    public PrudpPacketType Type { get; set; }

    /// <summary>Флаги.</summary>
    public PrudpFlags Flags { get; set; }

    /// <summary>Тип источника.</summary>
    public byte SourceType { get; set; }

    /// <summary>Порт источника.</summary>
    public byte SourcePort { get; set; }

    /// <summary>Тип назначения.</summary>
    public byte DestType { get; set; }

    /// <summary>Порт назначения.</summary>
    public byte DestPort { get; set; }

    /// <summary>Идентификатор фрагмента.</summary>
    public byte FragmentId { get; set; }

    /// <summary>Идентификатор пакета.</summary>
    public ushort PacketId { get; set; }

    /// <summary>Подпись отправителя в CONNECT (без флага подтверждения).</summary>
    public byte[]? Signature { get; set; }

    /// <summary>Подпись соединения сервера в SYN с подтверждением.</summary>
    public byte[]? ConnectionSignature { get; set; }

    /// <summary>Младшая версия PRUDP.</summary>
    public byte MinorVersion { get; set; }

    /// <summary>Набор поддерживаемых функций PRUDP.</summary>
    public uint SupportedFunc { get; set; }

    /// <summary>Полезная нагрузка.</summary>
    public byte[] Payload { get; set; } = [];

    /// <summary>Проверяет, установлен ли флаг.</summary>
    public bool HasFlag(PrudpFlags flag) => (Flags & flag) != 0;
}
