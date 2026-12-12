using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки чтения списков NEX, включая порчу счётчиком больше остатка байт.
/// </summary>
public class StreamReaderListTests
{
    [Fact]
    public void ReadList_ReadsCountAndElements()
    {
        // Счётчик 2, затем два элемента u32: 7 и 9.
        var reader = TestSupport.CreateReader(
            0x02, 0x00, 0x00, 0x00,
            0x07, 0x00, 0x00, 0x00,
            0x09, 0x00, 0x00, 0x00);

        Assert.Equal(new uint[] { 7, 9 }, reader.ReadList(static item => item.ReadU32()));
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void ReadList_CountGreaterThanRemaining_SetsError()
    {
        // Счётчик 5, а после него осталось только 2 байта.
        var reader = TestSupport.CreateReader(0x05, 0x00, 0x00, 0x00, 0x01, 0x02);

        var list = reader.ReadList(static item => item.ReadU8());

        Assert.Empty(list);
        Assert.True(reader.HasError);
    }

    [Fact]
    public void ReadList_CountEqualsRemaining_IsAccepted()
    {
        // Счётчик 2 и ровно 2 байта остатка: по одному байту на элемент.
        var reader = TestSupport.CreateReader(0x02, 0x00, 0x00, 0x00, 0x0A, 0x0B);

        Assert.Equal(TestSupport.Bytes(0x0A, 0x0B), reader.ReadList(static item => item.ReadU8()));
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadList_ZeroCount_ReturnsEmptyList()
    {
        var reader = TestSupport.CreateReader(0x00, 0x00, 0x00, 0x00);

        Assert.Empty(reader.ReadList(static item => item.ReadU32()));
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadList_TruncatedElement_ReadsZerosAndSetsError()
    {
        // Счётчик 2: первый элемент u32 полный, от второго осталось 2 байта.
        var reader = TestSupport.CreateReader(
            0x02, 0x00, 0x00, 0x00,
            0x01, 0x00, 0x00, 0x00,
            0x02, 0x00);

        var list = reader.ReadList(static item => item.ReadU32());

        Assert.Equal(new uint[] { 1, 0 }, list);
        Assert.True(reader.HasError);
    }

    [Fact]
    public void ReadList_CountGreaterThanInt32_IsRejected()
    {
        // Счётчик 0xFFFFFFFF: больше любого возможного числа байт.
        var reader = TestSupport.CreateReader(0xFF, 0xFF, 0xFF, 0xFF);

        Assert.Empty(reader.ReadList(static item => item.ReadU8()));
        Assert.True(reader.HasError);
    }

    [Fact]
    public void ReadList_ChecksCountAgainstSubstreamRemaining()
    {
        // В блобе лежит счётчик 3 и один байт: внутри вложенного потока это порча,
        // даже если в родительском потоке байт осталось больше. Ошибка вложенного потока
        // доходит и до родительского.
        var reader = TestSupport.CreateReader(
            0x05, 0x00, 0x00, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01, 0x02, 0x03, 0x04);

        var substream = reader.ReadSubstream();
        var list = substream.ReadList(static item => item.ReadU8());

        Assert.Empty(list);
        Assert.True(substream.HasError);
        Assert.True(reader.HasError);
        Assert.Same(substream.Error, reader.Error);
    }

    [Fact]
    public void ReadList_OfStrings_ReadsElements()
    {
        var reader = TestSupport.WriteThenRead(
            writer => writer.WriteList(new[] { "раз", "два" }, static (output, value) => output.WriteString(value)));

        Assert.Equal(new[] { "раз", "два" }, reader.ReadList(static item => item.ReadString()));
        TestSupport.AssertConsumed(reader);
    }
}
