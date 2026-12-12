using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки чтения строк NEX и адреса станции, включая обрыв данных.
/// </summary>
public class StreamReaderStringTests
{
    [Fact]
    public void ReadString_StripsTerminator()
    {
        var reader = TestSupport.CreateReader(0x05, 0x00, 0x72, 0x75, 0x6E, 0x78, 0x00);

        // Длина 5: символы «runx» и терминатор; терминатор отбрасывается.
        Assert.Equal("runx", reader.ReadString());
        Assert.Equal(0, reader.Remaining);
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadString_WithoutTerminator_KeepsAllBytes()
    {
        var reader = TestSupport.CreateReader(0x03, 0x00, 0x61, 0x62, 0x63);

        // Длина 3, последний байт 0x63 не ноль: отбрасывать нечего, остаются все три символа «abc».
        Assert.Equal("abc", reader.ReadString());
    }

    [Fact]
    public void ReadString_ZeroLength_ReturnsEmpty()
    {
        var reader = TestSupport.CreateReader(0x00, 0x00, 0xFF);

        // Длина 0: читается только префикс, следующий байт остаётся в потоке.
        Assert.Equal(string.Empty, reader.ReadString());
        Assert.Equal(1, reader.Remaining);
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadString_OnlyTerminator_ReturnsEmpty()
    {
        var reader = TestSupport.CreateReader(0x01, 0x00, 0x00);

        // Длина 1: только терминатор, который отбрасывается.
        Assert.Equal(string.Empty, reader.ReadString());
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadString_DecodesUtf8()
    {
        var reader = TestSupport.CreateReader(0x05, 0x00, 0xD0, 0xB6, 0xD1, 0x8F, 0x00);

        // 0xD0 0xB6: «ж»; 0xD1 0x8F: «я»; завершающий 0x00 отбрасывается.
        Assert.Equal("жя", reader.ReadString());
    }

    [Fact]
    public void ReadString_TruncatedBody_ReturnsEmptyAndSetsError()
    {
        // Длина 5 объявлена, но после префикса лежат только 2 байта.
        var reader = TestSupport.CreateReader(0x05, 0x00, 0x72, 0x75);

        Assert.Equal(string.Empty, reader.ReadString());
        Assert.True(reader.HasError);
        Assert.IsType<EndOfStreamException>(reader.Error);
    }

    [Fact]
    public void ReadString_TruncatedLengthPrefix_ReturnsEmptyAndSetsError()
    {
        // От префикса u16 остался один байт.
        var reader = TestSupport.CreateReader(0x05);

        Assert.Equal(string.Empty, reader.ReadString());
        Assert.True(reader.HasError);
    }

    [Fact]
    public void ReadStationUrl_ParsesString()
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteStationUrl(StationUrl.Parse("prudp:/port=40001")));

        var url = reader.ReadStationUrl();

        Assert.Equal("prudp", url.Scheme);
        Assert.Equal("40001", url.Get("port"));
        Assert.False(reader.HasError);
    }
}
