using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки изменения параметров адреса станции: порядок ключей, целые числа, удаление и копия.
/// </summary>
public class StationUrlParameterTests
{
    [Fact]
    public void Set_NewKeyAppendsToOrder()
    {
        var url = StationUrl.Parse("prudp:/a=1;b=2");

        url.Set("c", "3");

        Assert.Equal("prudp:/a=1;b=2;c=3", url.ToString());
    }

    [Fact]
    public void Set_ExistingKeyKeepsItsPosition()
    {
        var url = StationUrl.Parse("prudp:/a=1;b=2;c=3");

        url.Set("b", "9");

        // Ключ уже был: меняется значение, позиция не меняется.
        Assert.Equal("prudp:/a=1;b=9;c=3", url.ToString());
    }

    [Fact]
    public void SetInt_WritesDecimalNumber()
    {
        var url = new StationUrl("prudp");

        url.SetInt("port", 40001);
        url.SetInt("type", -2);

        Assert.Equal("prudp:/port=40001;type=-2", url.ToString());
    }

    [Fact]
    public void Get_MissingKey_ReturnsEmptyString()
    {
        var url = StationUrl.Parse("prudp:/a=1");

        Assert.Equal(string.Empty, url.Get("missing"));
    }

    [Fact]
    public void Get_PresentKeyWithEmptyValue_ReturnsEmptyString()
    {
        var url = StationUrl.Parse("prudp:/a=");

        Assert.Equal(string.Empty, url.Get("a"));
        Assert.True(url.Has("a"));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("12x")]
    [InlineData(" 12")]
    [InlineData("12 ")]
    public void GetInt_NonNumericValue_ReturnsZero(string raw)
    {
        var url = new StationUrl("prudp");
        url.Set("n", raw);

        Assert.Equal(0, url.GetInt("n"));
    }

    [Theory]
    [InlineData("40001", 40001)]
    [InlineData("+7", 7)] // явный знак «плюс» допустим
    [InlineData("-5", -5)] // отрицательные числа читаются
    [InlineData("2147483647", int.MaxValue)]
    public void GetInt_ParsesDecimalNumber(string raw, int expected)
    {
        var url = new StationUrl("prudp");
        url.Set("n", raw);

        Assert.Equal(expected, url.GetInt("n"));
    }

    [Fact]
    public void GetInt_ValueOutOfRange_ReturnsZero()
    {
        var url = new StationUrl("prudp");
        url.Set("n", "3000000000"); // больше int.MaxValue

        // Число не помещается в 32 бита и не читается, само значение остаётся доступно как строка.
        Assert.Equal(0, url.GetInt("n"));
        Assert.Equal("3000000000", url.Get("n"));
    }

    [Fact]
    public void GetInt_MissingKey_ReturnsZero()
    {
        Assert.Equal(0, new StationUrl("prudp").GetInt("missing"));
    }

    [Fact]
    public void Has_ReportsPresence()
    {
        var url = StationUrl.Parse("prudp:/a=1;b=");

        Assert.True(url.Has("a"));
        Assert.True(url.Has("b"));
        Assert.False(url.Has("c"));
    }

    [Fact]
    public void Keys_AreCaseSensitive()
    {
        var url = StationUrl.Parse("prudp:/PID=1;pid=2");

        Assert.Equal(1, url.GetInt("PID"));
        Assert.Equal(2, url.GetInt("pid"));
    }

    [Fact]
    public void Remove_DropsParameterAndItsPosition()
    {
        var url = StationUrl.Parse("prudp:/a=1;b=2;c=3");

        url.Remove("b");

        // Удалённый ключ не выводится как «b=»: на линии его больше нет.
        Assert.Equal("prudp:/a=1;c=3", url.ToString());
        Assert.False(url.Has("b"));
    }

    [Fact]
    public void Remove_MissingKey_DoesNothing()
    {
        var url = StationUrl.Parse("prudp:/a=1");

        url.Remove("zzz");

        Assert.Equal("prudp:/a=1", url.ToString());
    }

    [Fact]
    public void Copy_IsIndependent()
    {
        var original = StationUrl.Parse("prudp:/a=1;b=2");

        var copy = original.Copy();
        copy.Set("a", "9");
        copy.Remove("b");
        original.Set("c", "3");

        Assert.Equal("prudp:/a=9", copy.ToString());
        Assert.Equal("prudp:/a=1;b=2;c=3", original.ToString());
    }

    [Fact]
    public void Constructor_DefaultSchemeIsPrudp()
    {
        Assert.Equal("prudp", new StationUrl().Scheme);
        Assert.Equal("prudp:/", new StationUrl().ToString());
    }

    [Fact]
    public void Constructor_EmptySchemeIsReplacedByPrudp()
    {
        Assert.Equal("prudp", new StationUrl(string.Empty).Scheme);
    }

    [Fact]
    public void Constructor_CustomSchemeIsKept()
    {
        Assert.Equal("prudps", new StationUrl("prudps").Scheme);
    }

    [Fact]
    public void Set_NullArguments_Throw()
    {
        var url = new StationUrl("prudp");

        Assert.Throws<ArgumentNullException>(() => url.Set(null!, "1"));
        Assert.Throws<ArgumentNullException>(() => url.Set("a", null!));
    }
}
