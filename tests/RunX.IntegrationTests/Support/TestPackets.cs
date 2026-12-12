using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Собственные пакеты клиента PRUDP для сквозных тестов. Адреса выбраны произвольно.
/// </summary>
internal static class TestPackets
{
    /// <summary>Тип виртуального порта клиента.</summary>
    public const byte ClientType = 10;

    /// <summary>Виртуальный порт клиента.</summary>
    public const byte ClientPort = 15;

    /// <summary>Тип виртуального порта сервера.</summary>
    public const byte ServerType = 10;

    /// <summary>Виртуальный порт сервера.</summary>
    public const byte ServerPort = 1;

    /// <summary>SYN клиента с флагом NeedAck и младшей версией 5.</summary>
    public static PrudpPacket Syn() => new()
    {
        Type = PrudpPacketType.Syn,
        Flags = PrudpFlags.NeedAck,
        SourceType = ClientType,
        SourcePort = ClientPort,
        DestType = ServerType,
        DestPort = ServerPort,
        MinorVersion = 5,
    };

    /// <summary>CONNECT клиента: подписывается ключом доступа поверх подписи соединения.</summary>
    public static PrudpPacket Connect(
        string accessKey,
        byte[]? connectionSignature,
        byte[] ticket,
        IPacketSignatureCalculator signatures)
    {
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Connect,
            Flags = PrudpFlags.NeedAck,
            SourceType = ClientType,
            SourcePort = ClientPort,
            DestType = ServerType,
            DestPort = ServerPort,
            MinorVersion = 5,
            PacketId = 1,
            Payload = ticket,
        };
        packet.Signature = signatures.Compute(accessKey, packet, connectionSignature ?? []);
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

    /// <summary>Подтверждение одного пакета: DATA с флагом Ack.</summary>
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
}
