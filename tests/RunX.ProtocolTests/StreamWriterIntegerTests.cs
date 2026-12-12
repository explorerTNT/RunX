using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки записи целых чисел. Ожидаемые байты выведены из описания формата:
/// многобайтовые значения записываются little-endian, то есть младший байт первым,
/// а отрицательные значения идут в дополнительном коде.
/// </summary>
public class StreamWriterIntegerTests
{
    [Fact]
    public void WriteU8_WritesSingleByte()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteU8(0xAB);

        // 0xAB: значение u8 записывается как есть.
        Assert.Equal(TestSupport.Bytes(0xAB), writer.ToArray());
    }

    [Fact]
    public void WriteU16_WritesLittleEndian()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteU16(0x1234);

        // 0x34: младший байт числа 0x1234; 0x12: старший байт.
        Assert.Equal(TestSupport.Bytes(0x34, 0x12), writer.ToArray());
    }

    [Fact]
    public void WriteU32_WritesLittleEndian()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteU32(0x12345678);

        // 0x78, 0x56, 0x34, 0x12: байты числа 0x12345678 от младшего к старшему.
        Assert.Equal(TestSupport.Bytes(0x78, 0x56, 0x34, 0x12), writer.ToArray());
    }

    [Fact]
    public void WriteU64_WritesLittleEndian()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteU64(0x0123456789ABCDEF);

        // Байты числа 0x0123456789ABCDEF от младшего к старшему.
        Assert.Equal(
            TestSupport.Bytes(0xEF, 0xCD, 0xAB, 0x89, 0x67, 0x45, 0x23, 0x01),
            writer.ToArray());
    }

    [Theory]
    [InlineData(-2, 0xFE)] // дополнительный код: 256 - 2 = 254 = 0xFE
    [InlineData(-128, 0x80)] // минимальное sbyte
    [InlineData(127, 0x7F)] // максимальное sbyte
    [InlineData(5, 0x05)] // положительное значение совпадает с прямым кодом
    public void WriteS8_WritesTwosComplement(sbyte value, byte expected)
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteS8(value);

        Assert.Equal(TestSupport.Bytes(expected), writer.ToArray());
    }

    [Theory]
    [InlineData(-2, 0xFE, 0xFF)] // 0xFFFE: дополнительный код -2 в 16 битах
    [InlineData(-32768, 0x00, 0x80)] // 0x8000: минимальное short
    [InlineData(0x1234, 0x34, 0x12)] // положительное значение как u16
    public void WriteS16_WritesTwosComplement(short value, byte low, byte high)
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteS16(value);

        Assert.Equal(TestSupport.Bytes(low, high), writer.ToArray());
    }

    [Theory]
    [InlineData(-2, 0xFE, 0xFF, 0xFF, 0xFF)] // 0xFFFFFFFE: дополнительный код -2 в 32 битах
    [InlineData(0x12345678, 0x78, 0x56, 0x34, 0x12)] // положительное значение как u32
    public void WriteS32_WritesTwosComplement(int value, byte b0, byte b1, byte b2, byte b3)
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteS32(value);

        Assert.Equal(TestSupport.Bytes(b0, b1, b2, b3), writer.ToArray());
    }

    [Fact]
    public void WriteS64_WritesTwosComplement()
    {
        var writer = TestSupport.CreateWriter();

        // Минимальное long: знак в старшем бите, остальные биты нулевые.
        writer.WriteS64(long.MinValue);

        Assert.Equal(
            TestSupport.Bytes(0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x80),
            writer.ToArray());
    }

    [Fact]
    public void WriteResult_WritesU32()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteResult(0x00010002);

        // 0x02, 0x00, 0x01, 0x00: байты кода 0x00010002 от младшего к старшему.
        Assert.Equal(TestSupport.Bytes(0x02, 0x00, 0x01, 0x00), writer.ToArray());
    }

    [Fact]
    public void WriteDateTime_WritesU64()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteDateTime(0x1122334455667788);

        // Байты упакованной отметки от младшего к старшему.
        Assert.Equal(
            TestSupport.Bytes(0x88, 0x77, 0x66, 0x55, 0x44, 0x33, 0x22, 0x11),
            writer.ToArray());
    }
}
