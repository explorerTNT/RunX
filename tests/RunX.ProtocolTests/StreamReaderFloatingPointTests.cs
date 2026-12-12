using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки чтения чисел с плавающей точкой и логических значений.
/// </summary>
public class StreamReaderFloatingPointTests
{
    [Fact]
    public void ReadFloat_ReadsBitPattern()
    {
        var reader = TestSupport.CreateReader(0x00, 0x00, 0xC0, 0x3F);

        // 0x3FC00000: IEEE 754 binary32 числа 1.5.
        Assert.Equal(1.5f, reader.ReadFloat());
    }

    [Fact]
    public void ReadFloat_PreservesNegativeZero()
    {
        var reader = TestSupport.CreateReader(0x00, 0x00, 0x00, 0x80);

        // 0x80000000: отрицательный ноль, знак сохраняется побитово.
        Assert.Equal(0x80000000u, BitConverter.SingleToUInt32Bits(reader.ReadFloat()));
    }

    [Fact]
    public void ReadDouble_ReadsBitPattern()
    {
        var reader = TestSupport.CreateReader(0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xF8, 0x3F);

        // 0x3FF8000000000000: IEEE 754 binary64 числа 1.5.
        Assert.Equal(1.5, reader.ReadDouble());
    }

    [Theory]
    [InlineData(0x01, true)]
    [InlineData(0x7F, true)] // любой ненулевой байт означает истину
    [InlineData(0x00, false)]
    public void ReadBool_ReadsNonZeroAsTrue(byte raw, bool expected)
    {
        var reader = TestSupport.CreateReader(raw);

        Assert.Equal(expected, reader.ReadBool());
    }
}
