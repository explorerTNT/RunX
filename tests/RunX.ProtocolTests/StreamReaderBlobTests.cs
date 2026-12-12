using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки чтения блобов с префиксом длины, включая обрыв данных.
/// </summary>
public class StreamReaderBlobTests
{
    [Fact]
    public void ReadBuffer_ReadsLengthPrefixedBlob()
    {
        // Длина 2, тело из двух байт, за блобом ещё один байт.
        var reader = TestSupport.CreateReader(0x02, 0x00, 0x00, 0x00, 0x0A, 0x0B, 0xCC);

        Assert.Equal(TestSupport.Bytes(0x0A, 0x0B), reader.ReadBuffer().ToArray());
        Assert.Equal(1, reader.Remaining);
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadBuffer_Empty_ReadsZeroLength()
    {
        var reader = TestSupport.CreateReader(0x00, 0x00, 0x00, 0x00);

        // Длина 0: пустой блоб, ошибка не записывается.
        Assert.Equal(0, reader.ReadBuffer().Length);
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadBuffer_Truncated_ReturnsEmptyAndSetsError()
    {
        // Длина 3 объявлена, в теле один байт.
        var reader = TestSupport.CreateReader(0x03, 0x00, 0x00, 0x00, 0x0A);

        Assert.Equal(0, reader.ReadBuffer().Length);
        Assert.True(reader.HasError);
    }

    [Fact]
    public void ReadBuffer_LengthBeyondInt32_IsRejected()
    {
        // Длина 0xFFFFFFFF больше любых данных; усечение до отрицательного числа не допускается.
        var reader = TestSupport.CreateReader(0xFF, 0xFF, 0xFF, 0xFF);

        Assert.Equal(0, reader.ReadBuffer().Length);
        Assert.True(reader.HasError);
    }

    [Fact]
    public void ReadQBuffer_ReadsLengthPrefixedBlob()
    {
        var reader = TestSupport.CreateReader(0x02, 0x00, 0x0A, 0x0B);

        Assert.Equal(TestSupport.Bytes(0x0A, 0x0B), reader.ReadQBuffer().ToArray());
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadQBuffer_Truncated_ReturnsEmptyAndSetsError()
    {
        var reader = TestSupport.CreateReader(0x02, 0x00, 0x0A);

        Assert.Equal(0, reader.ReadQBuffer().Length);
        Assert.True(reader.HasError);
    }
}
