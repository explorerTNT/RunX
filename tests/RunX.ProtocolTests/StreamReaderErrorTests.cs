using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки отказоустойчивого дизайна чтения: первая ошибка запоминается, дальнейшее чтение
/// возвращает нули, проверка выполняется один раз в конце.
/// </summary>
public class StreamReaderErrorTests
{
    [Fact]
    public void TruncatedRead_ReturnsZerosAndKeepsFirstError()
    {
        // Двух байт не хватает для u32.
        var reader = TestSupport.CreateReader(0x01, 0x02);

        Assert.Equal(0u, reader.ReadU32());
        Assert.True(reader.HasError);
        var first = reader.Error;

        // Дальнейшее чтение возвращает нули, ошибка не заменяется, позиция не двигается.
        Assert.Equal(0, reader.ReadU8());
        Assert.Equal(0ul, reader.ReadU64());
        Assert.Equal(0, reader.ReadU16());
        Assert.Same(first, reader.Error);
        Assert.Equal(2, reader.Remaining);
    }

    [Fact]
    public void ReadBytes_AfterError_ReturnsEmptyWithoutThrowing()
    {
        var reader = TestSupport.CreateReader(0x01);
        reader.ReadU16();
        var first = reader.Error;

        Assert.True(reader.HasError);
        Assert.Equal(0, reader.ReadBytes(1).Length);
        Assert.Same(first, reader.Error);
    }

    [Fact]
    public void ReadBytes_NegativeCount_SetsError()
    {
        var reader = TestSupport.CreateReader(0x01);

        Assert.Equal(0, reader.ReadBytes(-1).Length);
        Assert.True(reader.HasError);
    }

    [Fact]
    public void ReadBytes_ZeroCountAfterError_KeepsFirstError()
    {
        var reader = TestSupport.CreateReader(0x01);
        reader.ReadU32();
        var first = reader.Error;

        Assert.Equal(0, reader.ReadBytes(0).Length);
        Assert.Same(first, reader.Error);
    }

    [Fact]
    public void TruncatedString_SetsErrorOnce()
    {
        // От префикса строки u16 остался один байт; следующие чтения возвращают пустые значения.
        var reader = TestSupport.CreateReader(0x05);

        Assert.Equal(string.Empty, reader.ReadString());
        Assert.True(reader.HasError);
        var first = reader.Error;

        Assert.Equal(string.Empty, reader.ReadString());
        Assert.Same(first, reader.Error);
    }

    [Fact]
    public void ReadAtEnd_ReturnsZeroAndSetsError()
    {
        var reader = TestSupport.CreateReader();

        Assert.Equal(0, reader.ReadU8());
        Assert.True(reader.HasError);
        Assert.True(reader.EndOfStream);
    }
}
