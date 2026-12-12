using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки заголовка пакета PRUDP-Lite. Заголовок (12 байт):
/// [0x80 magic][u8 размер опций][u16 размер полезной нагрузки][u8: тип источника в старших 4 битах,
/// тип назначения в младших][u8 порт источника][u8 порт назначения][u8 идентификатор фрагмента]
/// [u16: тип в младших 4 битах, флаги в остальных][u16 идентификатор пакета], затем опции и полезная нагрузка.
/// Многобайтовые поля little-endian. Опция: [id u8][длина u8][значение].
/// </summary>
public class PrudpLiteEncodeTests
{
    [Fact]
    public void Encode_PingWithAck_WritesExactHeader()
    {
        var bytes = PrudpTestData.Encode(PrudpTestData.PingAck());

        // 0x80: magic.
        // 0x00: размер блока опций (у PING опций нет).
        // 0x00, 0x00: размер полезной нагрузки 0.
        // 0x21: тип источника 2 в старших четырёх битах, тип назначения 1 в младших: (2 << 4) | 1.
        // 0x11: порт источника; 0x22: порт назначения; 0x00: идентификатор фрагмента.
        // 0x14, 0x00: тип Ping (4) и флаг Ack (1) в бите 4: 4 | (1 << 4) = 0x14.
        // 0x04, 0x03: идентификатор пакета 0x0304 little-endian.
        Assert.Equal(
            TestSupport.Bytes(0x80, 0x00, 0x00, 0x00, 0x21, 0x11, 0x22, 0x00, 0x14, 0x00, 0x04, 0x03),
            bytes);
    }

    [Fact]
    public void Encode_Data_WritesPayloadAfterHeader()
    {
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Data,
            Flags = PrudpFlags.Reliable | PrudpFlags.NeedAck | PrudpFlags.HasSize,
            SourceType = 3,
            SourcePort = 1,
            DestType = 3,
            DestPort = 1,
            FragmentId = 0,
            PacketId = 1,
            Payload = "runx"u8.ToArray(),
        };

        var bytes = PrudpTestData.Encode(packet);

        // 0x80, 0x00: magic и пустой блок опций.
        // 0x04, 0x00: размер полезной нагрузки 4.
        // 0x33: (3 << 4) | 3; 0x01, 0x01: порты; 0x00: фрагмент.
        // 0xE2, 0x00: тип Data (2) и флаги 0x00E в бите 4: 2 | (0x00E << 4) = 0xE2.
        // 0x01, 0x00: идентификатор пакета 1.
        // 0x72 'r', 0x75 'u', 0x6E 'n', 0x78 'x': полезная нагрузка «runx».
        Assert.Equal(
            TestSupport.Bytes(
                0x80, 0x00, 0x04, 0x00, 0x33, 0x01, 0x01, 0x00, 0xE2, 0x00, 0x01, 0x00,
                0x72, 0x75, 0x6E, 0x78),
            bytes);
    }

    [Fact]
    public void Encode_Data_WritesNoOptions()
    {
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Data,
            Flags = PrudpFlags.NeedAck,
            MinorVersion = 5,
            SupportedFunc = 7,
            Signature = PrudpTestData.Repeat(0xCD, 16),
            ConnectionSignature = PrudpTestData.Repeat(0xAB, 16),
        };

        var bytes = PrudpTestData.Encode(packet);

        // Опция версии относится только к SYN и CONNECT; для DATA блок опций пуст.
        Assert.Equal(TestSupport.Bytes(0x00), bytes[1..2]);
    }

    [Fact]
    public void Encode_MasksAddressTypesToNibbles()
    {
        var packet = PrudpTestData.PingAck();
        packet.SourceType = 0x1A;
        packet.DestType = 0x1B;

        var bytes = PrudpTestData.Encode(packet);

        // От типа источника 0x1A в старшие четыре бита попадает только его младшая четвёрка битов 0xA,
        // от типа назначения 0x1B остаётся 0xB: (0xA << 4) | 0xB = 0xAB.
        Assert.Equal(0xAB, bytes[4]);

        var decoded = Assert.Single(PrudpTestData.Decode(bytes).Packets);
        Assert.Equal(0x0A, decoded.SourceType);
        Assert.Equal(0x0B, decoded.DestType);
    }

    [Fact]
    public void Encode_DropsTopByteOfSupportedFunctions()
    {
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Syn,
            SupportedFunc = 0xAABBCCDD,
        };

        var bytes = PrudpTestData.Encode(packet);

        // Опция версии: id 0x00, длина 4, u32 = 0 | (0xAABBCCDD << 8); старший байт выходит за пределы поля.
        // little-endian байты значения 0xBBCCDD00: 0x00, 0xDD, 0xCC, 0xBB.
        Assert.Equal(TestSupport.Bytes(0x00, 0x04, 0x00, 0xDD, 0xCC, 0xBB), bytes[12..18]);
    }

    [Fact]
    public void Encode_PayloadTooLong_Throws()
    {
        var packet = new PrudpPacket { Type = PrudpPacketType.Data, Payload = new byte[65536] };

        Assert.Throws<OverflowException>(() => PrudpTestData.Encode(packet));
    }

    [Fact]
    public void Encode_OptionValueTooLong_Throws()
    {
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Syn,
            Flags = PrudpFlags.Ack,
            ConnectionSignature = new byte[256],
        };

        Assert.Throws<OverflowException>(() => PrudpTestData.Encode(packet));
    }

    [Fact]
    public void Encode_PayloadMaxLength_IsAccepted()
    {
        var packet = new PrudpPacket { Type = PrudpPacketType.Data, Payload = new byte[65535] };

        var bytes = PrudpTestData.Encode(packet);

        // 0xFF, 0xFF: размер полезной нагрузки 65535 как u16; всего 12 байт заголовка и 65535 байт нагрузки.
        Assert.Equal(PrudpLiteCodec.HeaderSize + 65535, bytes.Length);
        Assert.Equal(TestSupport.Bytes(0xFF, 0xFF), bytes[2..4]);
    }

    [Fact]
    public void Encode_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => PrudpTestData.Encode(null!));
    }

    [Fact]
    public void CodecConstants_MatchFormat()
    {
        // Константы двоичного формата: magic 0x80 и заголовок 12 байт.
        Assert.Equal(0x80, PrudpLiteCodec.Magic);
        Assert.Equal(12, PrudpLiteCodec.HeaderSize);
    }
}
