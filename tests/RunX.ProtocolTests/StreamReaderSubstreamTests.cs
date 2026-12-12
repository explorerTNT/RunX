using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки вложенных потоков: блоб с префиксом u32 становится самостоятельным потоком.
/// </summary>
public class StreamReaderSubstreamTests
{
    [Fact]
    public void ReadSubstream_ReadsLengthPrefixedBlob()
    {
        // Блоб длины 3 с телом 0xAA 0xBB 0xCC, за ним отдельный байт 0x7F.
        var reader = TestSupport.CreateReader(0x03, 0x00, 0x00, 0x00, 0xAA, 0xBB, 0xCC, 0x7F);

        var substream = reader.ReadSubstream();

        Assert.Equal(3, substream.Remaining);
        Assert.Equal(0xAA, substream.ReadU8());
        Assert.Equal(0xBB, substream.ReadU8());
        Assert.Equal(0xCC, substream.ReadU8());

        // Родительский поток стоит сразу за блобом.
        Assert.Equal(1, reader.Remaining);
        Assert.Equal(0x7F, reader.ReadU8());
        Assert.False(reader.HasError);
        Assert.False(substream.HasError);
    }

    [Fact]
    public void ReadSubstream_TruncatedBlob_SetsErrorOnParent()
    {
        // Блоб объявлен длиной 4, но в теле один байт.
        var reader = TestSupport.CreateReader(0x04, 0x00, 0x00, 0x00, 0xAA);

        var substream = reader.ReadSubstream();

        Assert.True(reader.HasError);
        Assert.Equal(0, substream.Remaining);
    }

    [Fact]
    public void ReadSubstream_ErrorInsideSubstream_ReachesParent()
    {
        // В блобе только 1 байт, а вложенный поток пытается прочитать u32.
        var reader = TestSupport.CreateReader(0x01, 0x00, 0x00, 0x00, 0xAA, 0x7F);

        var substream = reader.ReadSubstream();

        Assert.Equal(0u, substream.ReadU32());
        Assert.True(substream.HasError);

        // Ошибка видна и в родительском потоке: до корня доходит тот же объект ошибки.
        Assert.True(reader.HasError);
        Assert.Same(substream.Error, reader.Error);
        Assert.Contains("вложенного потока", reader.Error!.Message, StringComparison.Ordinal);

        // После ошибки родительский поток тоже перестаёт читать: порча не остаётся незамеченной.
        Assert.Equal(0, reader.ReadU8());
        Assert.Equal(1, reader.Remaining);
        Assert.Same(substream.Error, reader.Error);
    }

    [Fact]
    public void ReadSubstream_ErrorTwoLevelsDown_ReachesRootAndMiddle()
    {
        // Внешний блоб длины 5 содержит внутренний блоб длины 1 с байтом 0x42 и ещё три байта.
        var reader = TestSupport.CreateReader(
            0x05, 0x00, 0x00, 0x00,
            0x01, 0x00, 0x00, 0x00, 0x42,
            0x24, 0x25, 0x26);

        var outer = reader.ReadSubstream();
        var inner = outer.ReadSubstream();

        Assert.Equal(0u, inner.ReadU32());
        Assert.True(inner.HasError);

        // Ошибка самого глубокого потока видна на всех уровнях до корня.
        Assert.True(outer.HasError);
        Assert.True(reader.HasError);
        Assert.Same(inner.Error, outer.Error);
        Assert.Same(inner.Error, reader.Error);

        // Курсоры родительских потоков остаются за прочитанными блобами.
        Assert.Equal(0, outer.Remaining);
        Assert.Equal(3, reader.Remaining);
    }

    [Fact]
    public void ReadSubstream_FirstErrorIsKept()
    {
        // Ошибка вложенного потока приходит раньше, чем родительский поток наткнулся бы на обрыв.
        var reader = TestSupport.CreateReader(0x01, 0x00, 0x00, 0x00, 0xAA);

        var substream = reader.ReadSubstream();
        var nested = substream.ReadU64();
        _ = reader.ReadU32();

        Assert.True(reader.HasError);
        Assert.Contains("вложенного потока", reader.Error!.Message, StringComparison.Ordinal);
        Assert.Equal(0ul, nested);
    }

    [Fact]
    public void ReadSubstream_SharesSettingsWithParent()
    {
        var reader = TestSupport.CreateReader(0x00, 0x00, 0x00, 0x00);

        var substream = reader.ReadSubstream();

        Assert.Same(reader.Settings, substream.Settings);
    }

    [Fact]
    public void ReadSubstream_NestedTwice_KeepsBoundaries()
    {
        // Внешний блоб длины 6 содержит внутренний блоб длины 1 с байтом 0x42 и ещё байт 0x24.
        var reader = TestSupport.CreateReader(
            0x06, 0x00, 0x00, 0x00,
            0x01, 0x00, 0x00, 0x00, 0x42,
            0x24);

        var outer = reader.ReadSubstream();
        var inner = outer.ReadSubstream();

        Assert.Equal(0x42, inner.ReadU8());
        TestSupport.AssertConsumed(inner);

        // После внутреннего блоба внешний поток продолжает читать собственный остаток.
        Assert.Equal(0x24, outer.ReadU8());
        TestSupport.AssertConsumed(outer);
        TestSupport.AssertConsumed(reader);
    }
}
