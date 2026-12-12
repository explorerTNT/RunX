using System.Buffers.Binary;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Собственные тестовые данные для PRUDP-Lite: пакеты соединения, простые пакеты
/// и повторяющиеся байты. Адреса выбраны произвольно.
/// </summary>
internal static class PrudpTestData
{
    /// <summary>Тип виртуального порта клиента в тестах соединения.</summary>
    public const byte ClientType = 10;

    /// <summary>Виртуальный порт клиента в тестах соединения.</summary>
    public const byte ClientPort = 15;

    /// <summary>Тип виртуального порта сервера в тестах соединения.</summary>
    public const byte ServerType = 10;

    /// <summary>Виртуальный порт сервера в тестах соединения.</summary>
    public const byte ServerPort = 1;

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

    /// <summary>Разбирает ровно один пакет из одного сообщения транспорта.</summary>
    public static PrudpPacket DecodeSingle(byte[] frame) => Assert.Single(Decode(frame).Packets);

    /// <summary>SYN клиента с флагом NeedAck.</summary>
    public static PrudpPacket Syn(byte minorVersion = 5) => new()
    {
        Type = PrudpPacketType.Syn,
        Flags = PrudpFlags.NeedAck,
        SourceType = ClientType,
        SourcePort = ClientPort,
        DestType = ServerType,
        DestPort = ServerPort,
        MinorVersion = minorVersion,
    };

    /// <summary>
    /// CONNECT клиента: подписывается заданным ключом доступа поверх подписи соединения.
    /// Без флага NeedAck подпись не вычисляется.
    /// </summary>
    public static PrudpPacket Connect(
        string accessKey,
        byte[]? connectionSignature,
        byte[] ticket,
        PrudpFlags flags = PrudpFlags.NeedAck)
    {
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Connect,
            Flags = flags,
            SourceType = ClientType,
            SourcePort = ClientPort,
            DestType = ServerType,
            DestPort = ServerPort,
            MinorVersion = 5,
            PacketId = 1,
            Payload = ticket,
        };
        packet.Signature = TestSupport.Services.PacketSignatures.Compute(
            accessKey, packet, connectionSignature ?? []);
        return packet;
    }

    /// <summary>Надёжные данные: целый запрос RMC одним пакетом.</summary>
    public static PrudpPacket Data(ushort packetId, byte[] payload) => Fragment(packetId, 0, payload);

    /// <summary>Надёжные данные: фрагмент сообщения с заданным номером.</summary>
    public static PrudpPacket Fragment(ushort packetId, byte fragmentId, byte[] payload) => new()
    {
        Type = PrudpPacketType.Data,
        Flags = PrudpFlags.Reliable | PrudpFlags.NeedAck | PrudpFlags.HasSize,
        SourceType = ClientType,
        SourcePort = ClientPort,
        DestType = ServerType,
        DestPort = ServerPort,
        FragmentId = fragmentId,
        PacketId = packetId,
        Payload = payload,
    };

    /// <summary>PING клиента с заданными флагами.</summary>
    public static PrudpPacket Ping(ushort packetId, PrudpFlags flags = PrudpFlags.NeedAck) => new()
    {
        Type = PrudpPacketType.Ping,
        Flags = flags,
        SourceType = ClientType,
        SourcePort = ClientPort,
        DestType = ServerType,
        DestPort = ServerPort,
        PacketId = packetId,
    };

    /// <summary>DISCONNECT клиента с флагом NeedAck.</summary>
    public static PrudpPacket Disconnect(ushort packetId) => new()
    {
        Type = PrudpPacketType.Disconnect,
        Flags = PrudpFlags.NeedAck,
        SourceType = ClientType,
        SourcePort = ClientPort,
        DestType = ServerType,
        DestPort = ServerPort,
        PacketId = packetId,
    };

    /// <summary>Подтверждение одного пакета: DATA с флагом Ack и номером подтверждаемого пакета.</summary>
    public static PrudpPacket SingleAck(ushort packetId) => new()
    {
        Type = PrudpPacketType.Data,
        Flags = PrudpFlags.Ack,
        SourceType = ClientType,
        SourcePort = ClientPort,
        DestType = ServerType,
        DestPort = ServerPort,
        PacketId = packetId,
    };

    /// <summary>Сводное подтверждение MULTI-ACK: всё до базового номера и перечисленные номера.</summary>
    public static PrudpPacket MultiAckPacket(ushort baseSequence, params ushort[] extras)
    {
        var payload = new byte[MultiAck.HeaderSize + extras.Length * sizeof(ushort)];
        payload[1] = (byte)extras.Length;
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(2), baseSequence);
        for (var index = 0; index < extras.Length; index++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(MultiAck.HeaderSize + index * sizeof(ushort)), extras[index]);
        }

        return new PrudpPacket
        {
            Type = PrudpPacketType.Data,
            Flags = PrudpFlags.MultiAck,
            SourceType = ClientType,
            SourcePort = ClientPort,
            DestType = ServerType,
            DestPort = ServerPort,
            Payload = payload,
        };
    }
}
