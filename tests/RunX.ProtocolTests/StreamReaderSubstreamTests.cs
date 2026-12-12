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
    public void ReadSubstream_ErrorInsideSubstream_StaysLocal()
    {
        // В блобе только 1 байт, а вложенный поток пытается прочитать u32.
        var reader = TestSupport.CreateReader(0x01, 0x00, 0x00, 0x00, 0xAA, 0x7F);

        var substream = reader.ReadSubstream();

        Assert.Equal(0u, substream.ReadU32());
        Assert.True(substream.HasError);

        // Ошибка остаётся локальной: родительский поток блоб прочитал и продолжает работу.
        Assert.False(reader.HasError);
        Assert.Equal(0x7F, reader.ReadU8());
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
