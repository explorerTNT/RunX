using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки декодера на неверном и неполном вводе: обрезанные опции, неверный magic,
/// недостаточно данных для заголовка. Формат заголовка описан в <see cref="PrudpLiteEncodeTests"/>.
/// </summary>
public class PrudpLiteDecodeBoundaryTests
{
    [Fact]
    public void Decode_TruncatedOptionHeader_ReturnsError()
    {
        // Размер опций 1: от заголовка опции остался только id без байта длины.
        var buffer = TestSupport.Bytes(0x80, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x40, 0x00, 0x00, 0x00, 0x00);

        var result = PrudpTestData.Decode(buffer);

        Assert.Empty(result.Packets);
        Assert.IsType<InvalidDataException>(result.Error);
        Assert.Equal(buffer, result.Remainder.ToArray());
    }

    [Fact]
    public void Decode_OptionLongerThanBlock_ReturnsError()
    {
        // Опция версии объявляет длину 4, но в блоке опций после заголовка остался 1 байт.
        var buffer = TestSupport.Bytes(0x80, 0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x40, 0x00, 0x00, 0x00, 0x00, 0x04, 0x05);

        var result = PrudpTestData.Decode(buffer);

        Assert.Empty(result.Packets);
        Assert.IsType<InvalidDataException>(result.Error);
    }

    [Fact]
    public void Decode_OptionLongerThanBuffer_ReturnsError()
    {
        // Блок опций по заголовку пакета лежит целиком в буфере, но сама опция претендует
        // на 255 байт значения, которых в блоке нет.
        var buffer = TestSupport.Bytes(
            0x80, 0x04, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x40, 0x00, 0x00, 0x00,
            0x01, 0xFF, 0x01, 0x02);

        var result = PrudpTestData.Decode(buffer);

        Assert.Empty(result.Packets);
        Assert.IsType<InvalidDataException>(result.Error);
        Assert.Equal(buffer, result.Remainder.ToArray());
    }

    [Fact]
    public void Decode_InvalidMagic_ReturnsErrorAndWholeBufferAsRemainder()
    {
        // Первый байт 0x81 вместо 0x80.
        var buffer = TestSupport.Bytes(0x81, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x40, 0x00, 0x00, 0x00);

        var result = PrudpTestData.Decode(buffer);

        Assert.Empty(result.Packets);
        Assert.IsType<InvalidDataException>(result.Error);
        Assert.Equal(buffer, result.Remainder.ToArray());
    }

    [Fact]
    public void Decode_InvalidMagicAfterGoodPacket_ReturnsPacketsBeforeError()
    {
        var good = PrudpTestData.Encode(PrudpTestData.PingAck());
        byte[] bad = new byte[12];
        byte[] buffer = [.. good, .. bad];

        var result = PrudpTestData.Decode(buffer);

        // Пакет до ошибки возвращается; хвост начинается с пакета с ошибкой.
        Assert.Single(result.Packets);
        Assert.IsType<InvalidDataException>(result.Error);
        Assert.Equal(bad, result.Remainder.ToArray());
    }

    [Fact]
    public void Decode_BufferShorterThanHeader_WaitsForMoreData()
    {
        // 11 байт: меньше заголовка.
        var buffer = PrudpTestData.Encode(PrudpTestData.PingAck())[..11];

        var result = PrudpTestData.Decode(buffer);

        Assert.Empty(result.Packets);
        Assert.Null(result.Error);
        Assert.Equal(buffer, result.Remainder.ToArray());
    }

    [Fact]
    public void Decode_IncompletePayload_WaitsForMoreData()
    {
        // Заголовок объявляет 4 байта полезной нагрузки, в буфере только 2.
        var buffer = TestSupport.Bytes(0x80, 0x00, 0x04, 0x00, 0x00, 0x00, 0x00, 0x00, 0x20, 0x00, 0x01, 0x00, 0xAA, 0xBB);

        var result = PrudpTestData.Decode(buffer);

        Assert.Empty(result.Packets);
        Assert.Null(result.Error);
        Assert.Equal(buffer, result.Remainder.ToArray());
    }

    [Fact]
    public void Decode_IncompleteOptions_WaitsForMoreData()
    {
        // Заголовок объявляет 4 байта опций, в буфере только 2.
        var buffer = TestSupport.Bytes(0x80, 0x04, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x40, 0x00, 0x00, 0x00, 0x00, 0x04);

        var result = PrudpTestData.Decode(buffer);

        Assert.Empty(result.Packets);
        Assert.Null(result.Error);
        Assert.Equal(buffer, result.Remainder.ToArray());
    }
}
