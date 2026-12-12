using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки разбора заголовка пакета PRUDP-Lite и полезной нагрузки.
/// </summary>
public class PrudpLiteDecodeTests
{
    [Fact]
    public void Decode_ReadsHeaderFields()
    {
        var result = PrudpTestData.Decode(PrudpTestData.Encode(PrudpTestData.PingAck()));

        var packet = Assert.Single(result.Packets);
        Assert.Equal(PrudpPacketType.Ping, packet.Type);
        Assert.Equal(PrudpFlags.Ack, packet.Flags);
        Assert.Equal(2, packet.SourceType);
        Assert.Equal(0x11, packet.SourcePort);
        Assert.Equal(1, packet.DestType);
        Assert.Equal(0x22, packet.DestPort);
        Assert.Equal(0, packet.FragmentId);
        Assert.Equal(0x0304, packet.PacketId);
        Assert.Empty(packet.Payload);
        Assert.Null(result.Error);
        Assert.Equal(0, result.Remainder.Length);
    }

    [Fact]
    public void Decode_Data_RoundTrips()
    {
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Data,
            Flags = PrudpFlags.Reliable | PrudpFlags.NeedAck | PrudpFlags.HasSize,
            SourceType = 10,
            SourcePort = 1,
            DestType = 10,
            DestPort = 1,
            FragmentId = 3,
            PacketId = 513,
            Payload = PrudpTestData.Repeat(0x5A, 300),
        };

        var result = PrudpTestData.Decode(PrudpTestData.Encode(packet));

        var decoded = Assert.Single(result.Packets);
        Assert.Equal(packet.Type, decoded.Type);
        Assert.Equal(packet.Flags, decoded.Flags);
        Assert.Equal(packet.SourceType, decoded.SourceType);
        Assert.Equal(packet.SourcePort, decoded.SourcePort);
        Assert.Equal(packet.DestType, decoded.DestType);
        Assert.Equal(packet.DestPort, decoded.DestPort);
        Assert.Equal(packet.FragmentId, decoded.FragmentId);
        Assert.Equal(packet.PacketId, decoded.PacketId);
        Assert.Equal(packet.Payload, decoded.Payload);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Decode_PayloadIsIndependentOfInputBuffer()
    {
        var packet = new PrudpPacket { Type = PrudpPacketType.Data, Payload = [0x11, 0x22] };
        var buffer = PrudpTestData.Encode(packet);
        var decoded = Assert.Single(PrudpTestData.Decode(buffer).Packets);

        // Изменение исходного буфера не меняет уже разобранную полезную нагрузку.
        buffer[12] = 0x99;

        Assert.Equal(TestSupport.Bytes(0x11, 0x22), decoded.Payload);
    }

    [Fact]
    public void Decode_UnknownPacketType_IsPreserved()
    {
        // Тип 8 не входит в известные типы, флаги 0.
        var result = PrudpTestData.Decode(TestSupport.Bytes(0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x08, 0x00, 0x00, 0x00));

        var decoded = Assert.Single(result.Packets);

        Assert.Equal((PrudpPacketType)8, decoded.Type);
        Assert.Equal(PrudpFlags.None, decoded.Flags);
    }

    [Fact]
    public void Decode_KeepsAllFlags()
    {
        // Слово типа и флагов 0x2AE2: тип Data (2) в младших четырёх битах и флаги 0x2AE в бите 4;
        // в байтах little-endian это 0xE2, 0x2A. Идентификатор пакета 0xFFFF.
        var result = PrudpTestData.Decode(TestSupport.Bytes(0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xE2, 0x2A, 0xFF, 0xFF));

        var decoded = Assert.Single(result.Packets);

        Assert.Equal((PrudpFlags)0x2AE, decoded.Flags);
        Assert.Equal(PrudpFlags.MultiAck, decoded.Flags & PrudpFlags.MultiAck);
        Assert.Equal(ushort.MaxValue, decoded.PacketId);
    }

    [Fact]
    public void Decode_EmptyBuffer_ReturnsNothing()
    {
        var result = PrudpTestData.Decode([]);

        Assert.Empty(result.Packets);
        Assert.Equal(0, result.Remainder.Length);
        Assert.Null(result.Error);
    }

    [Fact]
    public void HasFlag_ReportsFlag()
    {
        var packet = new PrudpPacket { Flags = PrudpFlags.Ack | PrudpFlags.MultiAck };

        Assert.True(packet.HasFlag(PrudpFlags.Ack));
        Assert.True(packet.HasFlag(PrudpFlags.MultiAck));
        Assert.False(packet.HasFlag(PrudpFlags.NeedAck));
    }
}
