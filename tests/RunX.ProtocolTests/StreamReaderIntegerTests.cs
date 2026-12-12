using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки чтения целых чисел: little-endian, отрицательные в дополнительном коде.
/// </summary>
public class StreamReaderIntegerTests
{
    [Fact]
    public void ReadU8_ReadsBytesSequentially()
    {
        var reader = TestSupport.CreateReader(0x01, 0x02, 0x03);

        // 0x01, 0x02, 0x03: три значения u8 читаются по одному байту.
        Assert.Equal(0x01, reader.ReadU8());

        // После первого байта из трёх осталось два.
        Assert.Equal(2, reader.Remaining);
        Assert.Equal(0x02, reader.ReadU8());
        Assert.Equal(0x03, reader.ReadU8());

        // Все байты прочитаны, ошибок нет.
        Assert.False(reader.HasError);
        Assert.True(reader.EndOfStream);
        Assert.Equal(0, reader.Remaining);
    }

    [Fact]
    public void ReadU16_ReadsLittleEndian()
    {
        var reader = TestSupport.CreateReader(0x34, 0x12);

        // 0x34: младший байт; 0x12: старший байт числа 0x1234.
        Assert.Equal(0x1234, reader.ReadU16());
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadU32_ReadsLittleEndian()
    {
        var reader = TestSupport.CreateReader(0x78, 0x56, 0x34, 0x12);

        // Байты числа 0x12345678 от младшего к старшему.
        Assert.Equal(0x12345678u, reader.ReadU32());
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadU64_ReadsLittleEndian()
    {
        var reader = TestSupport.CreateReader(0xEF, 0xCD, 0xAB, 0x89, 0x67, 0x45, 0x23, 0x01);

        // Байты числа 0x0123456789ABCDEF от младшего к старшему.
        Assert.Equal(0x0123456789ABCDEFul, reader.ReadU64());
        Assert.False(reader.HasError);
    }

    [Theory]
    [InlineData(0xFE, -2)] // 0xFE = 254, дополнительный код даёт 254 - 256 = -2
    [InlineData(0x80, -128)] // 0x80 = 128, 128 - 256 = -128
    [InlineData(0x7F, 127)] // положительные значения читаются напрямую
    public void ReadS8_ReadsTwosComplement(byte raw, sbyte expected)
    {
        var reader = TestSupport.CreateReader(raw);

        Assert.Equal(expected, reader.ReadS8());
    }

    [Fact]
    public void ReadS16_ReadsTwosComplement()
    {
        var reader = TestSupport.CreateReader(0xFE, 0xFF);

        // 0xFFFE = 65534, 65534 - 65536 = -2.
        Assert.Equal(-2, reader.ReadS16());
    }

    [Fact]
    public void ReadS32_ReadsTwosComplement()
    {
        var reader = TestSupport.CreateReader(0xFE, 0xFF, 0xFF, 0xFF);

        // 0xFFFFFFFE = 4294967294, 4294967294 - 4294967296 = -2.
        Assert.Equal(-2, reader.ReadS32());
    }

    [Fact]
    public void ReadS64_ReadsTwosComplement()
    {
        var reader = TestSupport.CreateReader(0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x80);

        // Знаковый бит установлен, остальные нулевые: минимальное long.
        Assert.Equal(long.MinValue, reader.ReadS64());
    }

    [Fact]
    public void ReadResult_ReadsU32()
    {
        var reader = TestSupport.CreateReader(0x02, 0x00, 0x01, 0x00);

        Assert.Equal(0x00010002u, reader.ReadResult());
    }

    [Fact]
    public void ReadDateTime_ReadsU64()
    {
        var reader = TestSupport.CreateReader(0x88, 0x77, 0x66, 0x55, 0x44, 0x33, 0x22, 0x11);

        Assert.Equal(0x1122334455667788ul, reader.ReadDateTime());
    }
}
