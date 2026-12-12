using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки чтения словарей NEX, включая порчу счётчиком больше остатка байт.
/// </summary>
public class StreamReaderMapTests
{
    [Fact]
    public void ReadMap_ReadsCountAndPairs()
    {
        // Счётчик пар 2; ключ «k» (длина 2, 0x6B, терминатор) со значением 1, затем ключ «m» со значением 2.
        var reader = TestSupport.CreateReader(
            0x02, 0x00, 0x00, 0x00,
            0x02, 0x00, 0x6B, 0x00, 0x01,
            0x02, 0x00, 0x6D, 0x00, 0x02);

        var map = reader.ReadMap(static item => item.ReadString(), static item => item.ReadU8());

        Assert.Equal(2, map.Count);
        Assert.Equal(1, map["k"]);
        Assert.Equal(2, map["m"]);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void ReadMap_CountGreaterThanRemaining_SetsError()
    {
        // Счётчик пар 3, после него один байт.
        var reader = TestSupport.CreateReader(0x03, 0x00, 0x00, 0x00, 0x01);

        var map = reader.ReadMap(
            static item => item.ReadU8(),
            static item => item.ReadU8());

        Assert.Empty(map);
        Assert.True(reader.HasError);
    }

    [Fact]
    public void ReadMap_CountEqualsRemaining_IsAccepted()
    {
        // Счётчик пар 1 и ровно 1 байт остатка: ключ читается, для значения байт не хватает.
        var reader = TestSupport.CreateReader(0x01, 0x00, 0x00, 0x00, 0x0A);

        var map = reader.ReadMap(
            static item => item.ReadU8(),
            static item => item.ReadU8());

        var pair = Assert.Single(map);
        Assert.Equal(0x0A, pair.Key);
        Assert.Equal(0, pair.Value);
        Assert.True(reader.HasError);
    }

    [Fact]
    public void ReadMap_ZeroCount_ReturnsEmptyMap()
    {
        var reader = TestSupport.CreateReader(0x00, 0x00, 0x00, 0x00);

        Assert.Empty(reader.ReadMap(static item => item.ReadString(), static item => item.ReadU32()));
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadMap_DuplicateKeys_KeepLastValue()
    {
        // Счётчик пар 2; ключ «k» встречается дважды со значениями 1 и 2.
        var reader = TestSupport.CreateReader(
            0x02, 0x00, 0x00, 0x00,
            0x02, 0x00, 0x6B, 0x00, 0x01,
            0x02, 0x00, 0x6B, 0x00, 0x02);

        var result = reader.ReadMap(static item => item.ReadString(), static item => item.ReadU8());

        // Повтор ключа перезаписывает значение: остаётся одна пара со значением 2.
        Assert.Equal(2, result["k"]);
        Assert.Single(result);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void ReadMap_TruncatedValue_ReadsZeroForKeyAndSetsError()
    {
        // Счётчик пар 1; от значения после ключа «ab» не осталось ни байта.
        var reader = TestSupport.CreateReader(
            0x01, 0x00, 0x00, 0x00,
            0x03, 0x00, 0x61, 0x62, 0x00);

        var result = reader.ReadMap(static item => item.ReadString(), static item => item.ReadU32());

        Assert.Equal(0u, result["ab"]);
        Assert.True(reader.HasError);
    }
}
