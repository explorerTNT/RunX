using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки разбора опций пакета PRUDP-Lite. Опция: [id u8][длина u8][значение].
/// </summary>
public class PrudpLiteDecodeOptionsTests
{
    private static PrudpPacket DecodeSingle(params byte[] buffer) =>
        Assert.Single(PrudpTestData.Decode(buffer).Packets);

    [Fact]
    public void Decode_SynWithAck_RoundTripsOptions()
    {
        var signature = PrudpTestData.Repeat(0xAB, 16);
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Syn,
            Flags = PrudpFlags.Ack | PrudpFlags.HasSize,
            MinorVersion = 5,
            SupportedFunc = 0x010203,
            ConnectionSignature = signature,
        };

        var decoded = Assert.Single(PrudpTestData.Decode(PrudpTestData.Encode(packet)).Packets);

        Assert.Equal(5, decoded.MinorVersion);
        Assert.Equal(0x010203u, decoded.SupportedFunc);
        Assert.Equal(signature, decoded.ConnectionSignature);
        Assert.Null(decoded.Signature);
    }

    [Fact]
    public void Decode_Connect_RoundTripsSignature()
    {
        var signature = PrudpTestData.Repeat(0xCD, 16);
        var packet = new PrudpPacket
        {
            Type = PrudpPacketType.Connect,
            Flags = PrudpFlags.NeedAck,
            MinorVersion = 5,
            SupportedFunc = 1,
            Signature = signature,
        };

        var decoded = Assert.Single(PrudpTestData.Decode(PrudpTestData.Encode(packet)).Packets);

        Assert.Equal(5, decoded.MinorVersion);
        Assert.Equal(1u, decoded.SupportedFunc);
        Assert.Equal(signature, decoded.Signature);
        Assert.Null(decoded.ConnectionSignature);
    }

    [Fact]
    public void Decode_ReadsSupportOptionFromRawBytes()
    {
        // Заголовок SYN с размером опций 6; опция: id 0x00, длина 4, значение 0x01020305 little-endian.
        var decoded = DecodeSingle(
            0x80, 0x06, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x40, 0x00, 0x00, 0x00,
            0x00, 0x04, 0x05, 0x03, 0x02, 0x01);

        Assert.Equal(5, decoded.MinorVersion);
        Assert.Equal(0x010203u, decoded.SupportedFunc);
    }

    [Fact]
    public void Decode_IgnoresSupportOptionWithWrongLength()
    {
        // Опция версии объявляет длину 3 вместо 4: она пропускается, поля остаются нулевыми.
        var buffer = TestSupport.Bytes(
            0x80, 0x05, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x40, 0x00, 0x00, 0x00,
            0x00, 0x03, 0x05, 0x06, 0x07);

        var result = PrudpTestData.Decode(buffer);
        var decoded = Assert.Single(result.Packets);

        Assert.Equal(0, decoded.MinorVersion);
        Assert.Equal(0u, decoded.SupportedFunc);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Decode_SkipsUnknownOption()
    {
        // Опция с неизвестным id 0x7F и длиной 2 пропускается; за опциями лежит полезная нагрузка 0xCC.
        var decoded = DecodeSingle(
            0x80, 0x04, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x20, 0x00, 0x00, 0x00,
            0x7F, 0x02, 0xAA, 0xBB,
            0xCC);

        Assert.Equal(TestSupport.Bytes(0xCC), decoded.Payload);
        Assert.Null(decoded.Signature);
        Assert.Null(decoded.ConnectionSignature);
    }

    [Fact]
    public void Decode_ReadsSeveralOptionsInRow()
    {
        // Опция версии (6 байт), затем опция подписи соединения id 0x01 с телом 0xAA 0xBB 0xCC; всего 11 байт.
        var decoded = DecodeSingle(
            0x80, 0x0B, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x90, 0x00, 0x00, 0x00,
            0x00, 0x04, 0x05, 0x00, 0x00, 0x00,
            0x01, 0x03, 0xAA, 0xBB, 0xCC);

        Assert.Equal(5, decoded.MinorVersion);
        Assert.Equal(TestSupport.Bytes(0xAA, 0xBB, 0xCC), decoded.ConnectionSignature);
    }

    [Fact]
    public void Decode_ZeroLengthSignatureOption_IsEmptyArray()
    {
        var decoded = DecodeSingle(
            0x80, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x90, 0x00, 0x00, 0x00,
            0x01, 0x00);

        Assert.NotNull(decoded.ConnectionSignature);
        Assert.Empty(decoded.ConnectionSignature);
    }

    [Fact]
    public void Decode_LastOptionMayEndExactlyAtBlockBoundary()
    {
        // Опция версии ровно заполняет блок опций из 6 байт, за ней сразу полезная нагрузка.
        var decoded = DecodeSingle(
            0x80, 0x06, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x40, 0x00, 0x00, 0x00,
            0x00, 0x04, 0x05, 0x00, 0x00, 0x00,
            0xEE, 0xFF);

        Assert.Equal(5, decoded.MinorVersion);
        Assert.Equal(TestSupport.Bytes(0xEE, 0xFF), decoded.Payload);
    }
}
