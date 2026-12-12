using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки записи списков и словарей: счётчик u32, затем элементы или пары.
/// </summary>
public class StreamWriterCollectionTests
{
    [Fact]
    public void WriteList_WritesCountAndElements()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteList(
            new uint[] { 7, 8, 9 },
            static (output, value) => output.WriteU32(value));

        // 0x03, 0x00, 0x00, 0x00: счётчик элементов 3 как u32; далее три элемента u32.
        Assert.Equal(
            TestSupport.Bytes(
                0x03, 0x00, 0x00, 0x00,
                0x07, 0x00, 0x00, 0x00,
                0x08, 0x00, 0x00, 0x00,
                0x09, 0x00, 0x00, 0x00),
            writer.ToArray());
    }

    [Fact]
    public void WriteList_OfStrings_WritesEachElement()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteList(
            new[] { "a", "bc" },
            static (output, value) => output.WriteString(value));

        // Счётчик 2; «a»: длина 2, 0x61, терминатор; «bc»: длина 3, 0x62, 0x63, терминатор.
        Assert.Equal(
            TestSupport.Bytes(
                0x02, 0x00, 0x00, 0x00,
                0x02, 0x00, 0x61, 0x00,
                0x03, 0x00, 0x62, 0x63, 0x00),
            writer.ToArray());
    }

    [Fact]
    public void WriteList_Empty_WritesZeroCount()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteList(Array.Empty<uint>(), static (output, value) => output.WriteU32(value));

        Assert.Equal(TestSupport.Bytes(0x00, 0x00, 0x00, 0x00), writer.ToArray());
    }

    [Fact]
    public void WriteMap_WritesCountAndPairs()
    {
        var writer = TestSupport.CreateWriter();
        var map = new Dictionary<string, uint> { ["n"] = 5 };

        writer.WriteMap(
            map,
            static (output, key) => output.WriteString(key),
            static (output, value) => output.WriteU32(value));

        // 0x01, 0x00, 0x00, 0x00: счётчик пар 1 как u32.
        // 0x02, 0x00, 0x6E, 0x00: ключ «n» как строка NEX (длина 2, символ, терминатор).
        // 0x05, 0x00, 0x00, 0x00: значение 5 как u32.
        Assert.Equal(
            TestSupport.Bytes(
                0x01, 0x00, 0x00, 0x00,
                0x02, 0x00, 0x6E, 0x00,
                0x05, 0x00, 0x00, 0x00),
            writer.ToArray());
    }

    [Fact]
    public void WriteMap_WritesPairsInEnumerationOrder()
    {
        var writer = TestSupport.CreateWriter();

        // Словарь, отсортированный по ключу, даёт детерминированный порядок пар: сначала «a», затем «b».
        var map = new SortedDictionary<string, uint> { ["b"] = 2, ["a"] = 1 };

        writer.WriteMap(
            map,
            static (output, key) => output.WriteString(key),
            static (output, value) => output.WriteU32(value));

        Assert.Equal(
            TestSupport.Bytes(
                0x02, 0x00, 0x00, 0x00,
                0x02, 0x00, 0x61, 0x00, 0x01, 0x00, 0x00, 0x00,
                0x02, 0x00, 0x62, 0x00, 0x02, 0x00, 0x00, 0x00),
            writer.ToArray());
    }
}
