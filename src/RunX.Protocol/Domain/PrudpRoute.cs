namespace RunX.Protocol.Domain;

/// <summary>
/// Адресация пакетов соединения: виртуальные типы и порты источника и назначения.
/// Сервер отвечает как порт, к которому обратился клиент.
/// </summary>
/// <param name="SourceType">Тип источника (сторона, отправляющая пакет).</param>
/// <param name="SourcePort">Порт источника.</param>
/// <param name="DestType">Тип назначения.</param>
/// <param name="DestPort">Порт назначения.</param>
public readonly record struct PrudpRoute(byte SourceType, byte SourcePort, byte DestType, byte DestPort)
{
    /// <summary>Создаёт пустой пакет с адресацией этого маршрута.</summary>
    public PrudpPacket Create(PrudpPacketType type, PrudpFlags flags, byte fragmentId = 0, ushort packetId = 0) => new()
    {
        Type = type,
        Flags = flags,
        SourceType = SourceType,
        SourcePort = SourcePort,
        DestType = DestType,
        DestPort = DestPort,
        FragmentId = fragmentId,
        PacketId = packetId,
    };
}
