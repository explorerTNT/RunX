using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки значения Variant: [u8 метка типа][полезная нагрузка].
/// </summary>
public class VariantTests
{
    private static (byte[] Bytes, IStreamReader Reader) RoundTrip(Variant value)
    {
        var writer = TestSupport.CreateWriter();
        writer.WriteVariant(value);

        return (writer.ToArray(), TestSupport.Services.Streams.CreateReader(writer.Bytes, TestSupport.SwitchSettings));
    }

    [Fact]
    public void Nil_IsSingleZeroByte()
    {
        var (bytes, reader) = RoundTrip(new Variant { Type = VariantType.Nil });

        // 0x00: метка Nil без полезной нагрузки.
        Assert.Equal(TestSupport.Bytes(0x00), bytes);
        Assert.Equal(new Variant { Type = VariantType.Nil }, reader.ReadVariant());
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void Int64_WritesTagAndS64()
    {
        var (bytes, reader) = RoundTrip(new Variant { Type = VariantType.Int64, Int = -5 });

        // 0x01: метка Int64; 0xFF...FB: s64 -5 в дополнительном коде, младший байт первым.
        Assert.Equal(TestSupport.Bytes(0x01, 0xFB, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF), bytes);
        Assert.Equal(-5, reader.ReadVariant().Int);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void Uint64_WritesTagAndU64()
    {
        var (bytes, reader) = RoundTrip(new Variant { Type = VariantType.Uint64, Uint = 100 });

        // 0x06: метка Uint64; 100 = 0x64 как u64 little-endian.
        Assert.Equal(TestSupport.Bytes(0x06, 0x64, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00), bytes);
        Assert.Equal(100ul, reader.ReadVariant().Uint);
        TestSupport.AssertConsumed(reader);
    }

    [Theory]
    [InlineData(true, 0x01)]
    [InlineData(false, 0x00)]
    public void Bool_WritesTagAndOneByte(bool value, byte raw)
    {
        var (bytes, reader) = RoundTrip(new Variant { Type = VariantType.Bool, Bool = value });

        // 0x03: метка Bool; далее 1 для истины или 0 для лжи.
        Assert.Equal(TestSupport.Bytes(0x03, raw), bytes);
        Assert.Equal(value, reader.ReadVariant().Bool);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void String_WritesTagAndNexString()
    {
        var (bytes, reader) = RoundTrip(new Variant { Type = VariantType.String, String = "hi" });

        // 0x04: метка String; 0x03 0x00: длина 3 («hi» и терминатор); 0x68 'h', 0x69 'i'; 0x00: терминатор.
        Assert.Equal(TestSupport.Bytes(0x04, 0x03, 0x00, 0x68, 0x69, 0x00), bytes);
        Assert.Equal("hi", reader.ReadVariant().String);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void Double_WritesTagAndDouble()
    {
        var (bytes, reader) = RoundTrip(new Variant { Type = VariantType.Double, Double = 1.5 });

        // 0x02: метка Double; 1.5 = 0x3FF8000000000000 little-endian.
        Assert.Equal(TestSupport.Bytes(0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xF8, 0x3F), bytes);
        Assert.Equal(1.5, reader.ReadVariant().Double);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void DateTime_WritesTagAndPackedValue()
    {
        var (bytes, reader) = RoundTrip(
            new Variant { Type = VariantType.DateTime, Date = new NexDateTime(0x1122334455667788) });

        // 0x05: метка DateTime; далее упакованная отметка u64 little-endian.
        Assert.Equal(TestSupport.Bytes(0x05, 0x88, 0x77, 0x66, 0x55, 0x44, 0x33, 0x22, 0x11), bytes);
        Assert.Equal(0x1122334455667788ul, reader.ReadVariant().Date.Value);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void UnknownTag_IsWrittenAsSingleByte()
    {
        var (bytes, reader) = RoundTrip(new Variant { Type = (VariantType)0x55 });

        // 0x55: неизвестная метка записывается без полезной нагрузки и читается обратно одной меткой.
        Assert.Equal(TestSupport.Bytes(0x55), bytes);
        Assert.Equal((VariantType)0x55, reader.ReadVariant().Type);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void UnknownTag_IsReadWithoutPayload()
    {
        // 0x55: неизвестная метка; 0xAA 0xBB: следующие байты остаются в потоке нетронутыми.
        var reader = TestSupport.CreateReader(0x55, 0xAA, 0xBB);

        var value = reader.ReadVariant();

        Assert.Equal((VariantType)0x55, value.Type);
        Assert.Equal(TestSupport.Bytes(0xAA, 0xBB), reader.ReadAll().ToArray());
    }

    [Fact]
    public void EveryKnownTag_RoundTrips()
    {
        Variant[] values =
        [
            new() { Type = VariantType.Nil },
            new() { Type = VariantType.Int64, Int = -123456789 },
            new() { Type = VariantType.Uint64, Uint = ulong.MaxValue },
            new() { Type = VariantType.Double, Double = -0.5 },
            new() { Type = VariantType.Bool, Bool = true },
            new() { Type = VariantType.Bool, Bool = false },
            new() { Type = VariantType.String, String = "значение" },
            new() { Type = VariantType.DateTime, Date = NexDateTime.FromCalendar(2026, 6, 15, 12, 30, 45) },
        ];

        foreach (var value in values)
        {
            var (_, reader) = RoundTrip(value);

            Assert.Equal(value, reader.ReadVariant());
            TestSupport.AssertConsumed(reader);
        }
    }

    [Fact]
    public void TruncatedPayload_ReadsZerosAndSetsError()
    {
        // Метка Int64 объявлена, но полезной нагрузки нет.
        var reader = TestSupport.CreateReader(0x01);

        var value = reader.ReadVariant();

        Assert.Equal(VariantType.Int64, value.Type);
        Assert.Equal(0, value.Int);
        Assert.True(reader.HasError);
    }

    [Fact]
    public void Variant_InMap_RoundTrips()
    {
        var writer = TestSupport.CreateWriter();
        var values = new Dictionary<string, Variant>
        {
            ["mode"] = new() { Type = VariantType.Int64, Int = 3 },
            ["name"] = new() { Type = VariantType.String, String = "открыто" },
        };
        writer.WriteMap(
            values,
            static (output, key) => output.WriteString(key),
            static (output, value) => output.WriteVariant(value));
        var reader = TestSupport.Services.Streams.CreateReader(writer.Bytes, TestSupport.SwitchSettings);

        var result = reader.ReadMap(
            static item => item.ReadString(),
            static item => item.ReadVariant());

        Assert.Equal(2, result.Count);
        Assert.Equal(values["mode"], result["mode"]);
        Assert.Equal(values["name"], result["name"]);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void Constructor_CreatesNilWithEmptyString()
    {
        var value = new Variant();

        // Значение, созданное конструктором, имеет метку Nil и не содержит null в строке.
        Assert.Equal(VariantType.Nil, value.Type);
        Assert.Equal(string.Empty, value.String);
    }
}
