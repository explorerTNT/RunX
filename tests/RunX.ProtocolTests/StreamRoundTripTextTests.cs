using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Round-trip строк NEX с разным содержимым, включая многобайтовые символы и максимальную длину.
/// </summary>
public class StreamRoundTripTextTests
{
    [Theory]
    [InlineData("")]
    [InlineData("runx")]
    [InlineData("Привет, мир!")]
    [InlineData("смесь ascii и кириллицы")]
    public void String_RoundTrips(string value)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteString(value));

        Assert.Equal(value, reader.ReadString());
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void String_WithEmoji_RoundTrips()
    {
        const string value = "эмодзи \U0001F600 в строке";
        var reader = TestSupport.WriteThenRead(writer => writer.WriteString(value));

        Assert.Equal(value, reader.ReadString());
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void String_MaxLength_RoundTrips()
    {
        var value = new string('x', 65534);
        var reader = TestSupport.WriteThenRead(writer => writer.WriteString(value));

        Assert.Equal(value, reader.ReadString());
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void TwoStrings_AreSeparatedByLengthPrefix()
    {
        var reader = TestSupport.WriteThenRead(
            writer =>
            {
                writer.WriteString("ab");
                writer.WriteString("");
            });

        // Первая строка читается по своей длине, вторая начинается сразу за её терминатором.
        Assert.Equal("ab", reader.ReadString());
        Assert.Equal(string.Empty, reader.ReadString());
        TestSupport.AssertConsumed(reader);
    }
}
