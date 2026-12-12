using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки разбора и форматирования адреса станции NEX. Все адреса синтетические.
/// </summary>
public class StationUrlParseTests
{
    private const string Sample = "prudp:/address=192.0.2.10;port=40001;PID=7;RVCID=9;type=3";

    [Fact]
    public void Parse_ReadsSchemeAndParameters()
    {
        var url = StationUrl.Parse(Sample);

        Assert.Equal("prudp", url.Scheme);
        Assert.Equal("192.0.2.10", url.Get("address"));
        Assert.Equal(40001, url.GetInt("port"));
        Assert.Equal(7, url.GetInt("PID"));
        Assert.Equal(9, url.GetInt("RVCID"));
        Assert.Equal(3, url.GetInt("type"));
    }

    [Fact]
    public void ToString_PreservesParameterOrder()
    {
        var url = StationUrl.Parse(Sample);

        // Параметры выводятся в порядке первого появления.
        Assert.Equal(Sample, url.ToString());
    }

    [Fact]
    public void Parse_BuildsNewUrlEachTime()
    {
        var first = StationUrl.Parse(Sample);
        var second = StationUrl.Parse(Sample);

        // Разные экземпляры не влияют друг на друга.
        first.Set("port", "1");

        Assert.Equal(1, first.GetInt("port"));
        Assert.Equal(40001, second.GetInt("port"));
    }

    [Fact]
    public void Parse_EmptyString_ReturnsEmptyUrlWithoutScheme()
    {
        var url = StationUrl.Parse(string.Empty);

        // Схема по умолчанию не подставляется: результат пустой.
        Assert.Equal(string.Empty, url.Scheme);
        Assert.Equal(string.Empty, url.ToString());
    }

    [Fact]
    public void Parse_WithoutSeparator_ReturnsEmptyUrl()
    {
        var url = StationUrl.Parse("prudp");

        Assert.Equal(string.Empty, url.Scheme);
        Assert.Equal(string.Empty, url.Get("prudp"));
        Assert.Equal(string.Empty, url.ToString());
    }

    [Fact]
    public void Parse_OnlyScheme_ReturnsUrlWithoutParameters()
    {
        var url = StationUrl.Parse("prudp:/");

        Assert.Equal("prudp", url.Scheme);
        Assert.Equal("prudp:/", url.ToString());
    }

    [Fact]
    public void Parse_FieldWithoutEqualSign_IsIgnored()
    {
        var url = StationUrl.Parse("prudp:/a=1;junk;b=2");

        Assert.Equal("prudp:/a=1;b=2", url.ToString());
    }

    [Fact]
    public void Parse_ValueMayContainEqualSign()
    {
        var url = StationUrl.Parse("prudp:/token=a=b");

        // Разделитель берётся первый, остальное остаётся в значении.
        Assert.Equal("a=b", url.Get("token"));
    }

    [Fact]
    public void Parse_OtherScheme_IsKept()
    {
        var url = StationUrl.Parse("prudps:/port=1");

        Assert.Equal("prudps", url.Scheme);
        Assert.Equal("prudps:/port=1", url.ToString());
    }

    [Fact]
    public void Parse_UsesFirstSeparator()
    {
        var url = StationUrl.Parse("a:/k=:/v");

        // Разделитель «:/» ищется первый: дальнейшие входят в значения.
        Assert.Equal("a", url.Scheme);
        Assert.Equal(":/v", url.Get("k"));
    }

    [Fact]
    public void StationUrl_RoundTripsThroughStream()
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteStationUrl(StationUrl.Parse(Sample)));

        var url = reader.ReadStationUrl();

        Assert.Equal(Sample, url.ToString());
        Assert.False(reader.HasError);
    }
}
