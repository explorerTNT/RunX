using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки опций пакета PRUDP-Lite: опция версии и подписи.
/// Опция: [id u8][длина u8][значение]; опция версии несёт u32 = младшая версия | набор функций << 8.
/// </summary>
public class PrudpLiteEncodeOptionsTests
{
    [Fact]
    public void Encode_SynWithAck_WritesSupportAndConnectionSignatureOptions()
    {
        var signature = PrudpTestData.Repeat(0xAB, 16);
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Syn,
            Flags = PrudpFlags.Ack | PrudpFlags.HasSize,
            SourceType = 1,
            SourcePort = 1,
            DestType = 1,
            DestPort = 1,
            MinorVersion = 5,
            SupportedFunc = 0x010203,
            ConnectionSignature = signature,
        };

        var bytes = PrudpTestData.Encode(packet);

        // Заголовок: magic 0x80; размер опций 24 = 0x18 (6 байт на опцию версии и 18 на подпись);
        // полезная нагрузка 0; 0x11: (1 << 4) | 1; порты 1 и 1; фрагмент 0;
        // 0x90, 0x00: тип Syn (0) и флаги 0x009 в бите 4; идентификатор пакета 0.
        // Опция версии: id 0x00, длина 4, u32 = 5 | (0x010203 << 8) = 0x01020305 little-endian.
        // Опция подписи соединения: id 0x01, длина 16, 16 байт 0xAB.
        Assert.Equal(
            TestSupport.Bytes(
                0x80, 0x18, 0x00, 0x00, 0x11, 0x01, 0x01, 0x00, 0x90, 0x00, 0x00, 0x00,
                0x00, 0x04, 0x05, 0x03, 0x02, 0x01,
                0x01, 0x10, 0xAB, 0xAB, 0xAB, 0xAB, 0xAB, 0xAB, 0xAB, 0xAB,
                0xAB, 0xAB, 0xAB, 0xAB, 0xAB, 0xAB, 0xAB, 0xAB),
            bytes);
    }

    [Fact]
    public void Encode_Connect_WritesSupportAndSignatureOptions()
    {
        var signature = PrudpTestData.Repeat(0xCD, 16);
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Connect,
            Flags = PrudpFlags.NeedAck,
            MinorVersion = 5,
            PacketId = 1,
            Signature = signature,
        };

        var bytes = PrudpTestData.Encode(packet);

        // Заголовок: magic 0x80; размер опций 24 = 0x18; полезная нагрузка и адреса нулевые;
        // 0x41, 0x00: тип Connect (1) и флаг NeedAck (4) в бите 4: 1 | (4 << 4) = 0x41;
        // идентификатор пакета 1.
        // Опция версии: id 0x00, длина 4, u32 = 5 (набор функций 0).
        // Опция подписи Lite: id 128 = 0x80, длина 16, 16 байт 0xCD.
        Assert.Equal(
            TestSupport.Bytes(
                0x80, 0x18, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x41, 0x00, 0x01, 0x00,
                0x00, 0x04, 0x05, 0x00, 0x00, 0x00,
                0x80, 0x10, 0xCD, 0xCD, 0xCD, 0xCD, 0xCD, 0xCD, 0xCD, 0xCD,
                0xCD, 0xCD, 0xCD, 0xCD, 0xCD, 0xCD, 0xCD, 0xCD),
            bytes);
    }

    [Fact]
    public void Encode_ConnectWithAck_WritesSupportOptionOnly()
    {
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Connect,
            Flags = PrudpFlags.Ack | PrudpFlags.HasSize,
            MinorVersion = 5,
            PacketId = 1,
            Signature = PrudpTestData.Repeat(0xCD, 16),
        };

        var bytes = PrudpTestData.Encode(packet);

        // Размер опций 6: только опция версии. Подпись не пишется: её несёт только CONNECT без подтверждения.
        // 0x91, 0x00: тип Connect (1) и флаги 0x009 в бите 4.
        Assert.Equal(
            TestSupport.Bytes(
                0x80, 0x06, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x91, 0x00, 0x01, 0x00,
                0x00, 0x04, 0x05, 0x00, 0x00, 0x00),
            bytes);
    }

    [Fact]
    public void Encode_SynWithoutAck_WritesSupportOptionOnly()
    {
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Syn,
            Flags = PrudpFlags.NeedAck,
            MinorVersion = 3,
            ConnectionSignature = PrudpTestData.Repeat(0xAB, 16),
        };

        var bytes = PrudpTestData.Encode(packet);

        // Подпись соединения не пишется: её несёт только SYN с подтверждением.
        // 0x40, 0x00: тип Syn (0) и флаг NeedAck (4) в бите 4.
        Assert.Equal(
            TestSupport.Bytes(
                0x80, 0x06, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x40, 0x00, 0x00, 0x00,
                0x00, 0x04, 0x03, 0x00, 0x00, 0x00),
            bytes);
    }

    [Fact]
    public void Encode_SynWithAck_WithoutSignature_WritesEmptySignatureOption()
    {
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Syn,
            Flags = PrudpFlags.Ack,
        };

        var bytes = PrudpTestData.Encode(packet);

        // Размер опций 8: опция версии (6 байт) и опция подписи с нулевой длиной [id 0x01][0x00].
        // 0x10, 0x00: тип Syn (0) и флаг Ack (1) в бите 4.
        Assert.Equal(
            TestSupport.Bytes(
                0x80, 0x08, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x10, 0x00, 0x00, 0x00,
                0x00, 0x04, 0x00, 0x00, 0x00, 0x00,
                0x01, 0x00),
            bytes);
    }

    [Fact]
    public void Encode_OptionValues_FollowDeclaredOptionIds()
    {
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Connect,
            Flags = PrudpFlags.NeedAck,
            Signature = TestSupport.Bytes(0x01, 0x02),
        };

        var bytes = PrudpTestData.Encode(packet);

        // Идентификаторы опций взяты из перечисления: версия 0, подпись Lite 128.
        Assert.Equal((byte)PrudpLiteOption.Support, bytes[12]);
        Assert.Equal((byte)PrudpLiteOption.ConnectionSignatureLite, bytes[18]);
    }
}
