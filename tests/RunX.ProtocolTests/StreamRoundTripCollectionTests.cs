using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Round-trip списков и словарей через запись и чтение.
/// </summary>
public class StreamRoundTripCollectionTests
{
    [Fact]
    public void List_OfU32_RoundTrips()
    {
        uint[] values = [7, 8, 9];
        var reader = TestSupport.WriteThenRead(
            writer => writer.WriteList(values, static (output, value) => output.WriteU32(value)));

        Assert.Equal(values, reader.ReadList(static item => item.ReadU32()));
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void List_OfStrings_RoundTrips()
    {
        string[] values = ["раз", "два", "три"];
        var reader = TestSupport.WriteThenRead(
            writer => writer.WriteList(values, static (output, value) => output.WriteString(value)));

        Assert.Equal(values, reader.ReadList(static item => item.ReadString()));
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void List_Empty_RoundTrips()
    {
        var reader = TestSupport.WriteThenRead(
            writer => writer.WriteList(Array.Empty<ushort>(), static (output, value) => output.WriteU16(value)));

        Assert.Empty(reader.ReadList(static item => item.ReadU16()));
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void List_OfLists_RoundTrips()
    {
        List<List<uint>> values = [new() { 1, 2 }, [], new() { 3 }];
        var reader = TestSupport.WriteThenRead(
            writer => writer.WriteList(
                values,
                static (output, inner) => output.WriteList(inner, static (item, value) => item.WriteU32(value))));

        var result = reader.ReadList(
            static item => item.ReadList(static inner => inner.ReadU32()));

        Assert.Equal(3, result.Count);
        Assert.Equal(new uint[] { 1, 2 }, result[0]);
        Assert.Empty(result[1]);
        Assert.Equal(new uint[] { 3 }, result[2]);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void List_OfBuffers_RoundTrips()
    {
        byte[][] values = [TestSupport.Bytes(0x01), [], TestSupport.Bytes(0x02, 0x03)];
        var reader = TestSupport.WriteThenRead(
            writer => writer.WriteList(values, static (output, value) => output.WriteBuffer(value)));

        var result = reader.ReadList(static item => item.ReadBuffer().ToArray());

        Assert.Equal(values, result);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void Map_StringToU32_RoundTrips()
    {
        var values = new Dictionary<string, uint> { ["first"] = 1, ["second"] = 2 };
        var reader = TestSupport.WriteThenRead(
            writer => writer.WriteMap(
                values,
                static (output, key) => output.WriteString(key),
                static (output, value) => output.WriteU32(value)));

        var result = reader.ReadMap(
            static item => item.ReadString(),
            static item => item.ReadU32());

        Assert.Equal(2, result.Count);
        Assert.Equal(1u, result["first"]);
        Assert.Equal(2u, result["second"]);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void Map_Empty_RoundTrips()
    {
        var reader = TestSupport.WriteThenRead(
            writer => writer.WriteMap(
                new Dictionary<string, uint>(),
                static (output, key) => output.WriteString(key),
                static (output, value) => output.WriteU32(value)));

        Assert.Empty(reader.ReadMap(static item => item.ReadString(), static item => item.ReadU32()));
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void Map_KeepsPairOrderOfWrittenCollection()
    {
        // Пары, отсортированные по ключу, возвращаются в том же порядке.
        var values = new SortedDictionary<string, uint> { ["c"] = 3, ["a"] = 1, ["b"] = 2 };
        var reader = TestSupport.WriteThenRead(
            writer => writer.WriteMap(
                values,
                static (output, key) => output.WriteString(key),
                static (output, value) => output.WriteU32(value)));

        var result = reader.ReadMap(
            static item => item.ReadString(),
            static item => item.ReadU32());

        Assert.Equal(new[] { "a", "b", "c" }, result.Keys);
        TestSupport.AssertConsumed(reader);
    }
}
