using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки записи чисел с плавающей точкой и логических значений.
/// Числа записываются побитово: битовое представление IEEE 754 в порядке little-endian.
/// </summary>
public class StreamWriterFloatingPointTests
{
    [Fact]
    public void WriteFloat_WritesBitPatternLittleEndian()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteFloat(1.5f);

        // 1.5 = 1.1b * 2^0: знак 0, экспонента 127, мантисса 1000...0, то есть 0x3FC00000;
        // байты записываются от младшего к старшему.
        Assert.Equal(TestSupport.Bytes(0x00, 0x00, 0xC0, 0x3F), writer.ToArray());
    }

    [Fact]
    public void WriteFloat_WritesNegativeZeroBitPattern()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteFloat(-0.0f);

        // Отрицательный ноль: установлен только знаковый бит, 0x80000000, младшие байты нулевые.
        Assert.Equal(TestSupport.Bytes(0x00, 0x00, 0x00, 0x80), writer.ToArray());
    }

    [Fact]
    public void WriteDouble_WritesBitPatternLittleEndian()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteDouble(1.5);

        // 1.5 = 1.1b * 2^0: знак 0, экспонента 1023 (0x3FF), мантисса 1000...0,
        // то есть 0x3FF8000000000000, младшие байты первыми.
        Assert.Equal(
            TestSupport.Bytes(0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xF8, 0x3F),
            writer.ToArray());
    }

    [Theory]
    [InlineData(true, 0x01)]
    [InlineData(false, 0x00)]
    public void WriteBool_WritesOneOrZero(bool value, byte expected)
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteBool(value);

        Assert.Equal(TestSupport.Bytes(expected), writer.ToArray());
    }
}
