using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Собственные тестовые данные для PRUDP-Lite: простые пакеты и повторяющиеся байты.
/// </summary>
internal static class PrudpTestData
{
    /// <summary>Собирает массив из count повторов байта.</summary>
    public static byte[] Repeat(byte value, int count) => Enumerable.Repeat(value, count).ToArray();

    /// <summary>
    /// Пакет PING с подтверждением без опций и без нагрузки. Адреса выбраны произвольно.
    /// </summary>
    public static PrudpPacket PingAck() => new()
    {
        Type = PrudpPacketType.Ping,
        Flags = PrudpFlags.Ack,
        SourceType = 2,
        SourcePort = 0x11,
        DestType = 1,
        DestPort = 0x22,
        FragmentId = 0,
        PacketId = 0x0304,
    };

    /// <summary>
    /// Пакет PING с NeedAck, собранный прямо из байтов заголовка:
    /// magic 0x80; размер опций 0; размер нагрузки 0; адреса 0;
    /// слово типа и флагов: тип Ping (4) и флаг NeedAck (4): 4 | (4 << 4) = 0x44; идентификатор пакета.
    /// </summary>
    public static byte[] RawPingNeedAck(ushort packetId) =>
        [0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x44, 0x00, (byte)packetId, (byte)(packetId >> 8)];

    /// <summary>
    /// Пакет DATA с флагом Reliable, собранный прямо из байтов:
    /// слово типа и флагов: тип Data (2) и флаг Reliable (2): 2 | (2 << 4) = 0x22; затем полезная нагрузка.
    /// </summary>
    public static byte[] RawDataReliable(ushort packetId, params byte[] payload) =>
    [
        0x80, 0x00, (byte)payload.Length, 0x00, 0x00, 0x00, 0x00, 0x00, 0x22, 0x00, (byte)packetId, (byte)(packetId >> 8),
        .. payload,
    ];

    /// <summary>Кодирует пакет кодировщиком сервисов по умолчанию.</summary>
    public static byte[] Encode(PrudpPacket packet) => TestSupport.Services.PacketEncoder.Encode(packet);

    /// <summary>Декодирует буфер декодером сервисов по умолчанию.</summary>
    public static PacketDecodeResult Decode(byte[] buffer) => TestSupport.Services.PacketDecoder.DecodePackets(buffer);
}
