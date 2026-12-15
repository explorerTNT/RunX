using System.Globalization;
using System.Net;
using RunX.SystemServices.ConnectionTest;

namespace RunX.SystemServicesTests;

/// <summary>
/// Формат ответов: адрес IPv4 в записи IPv6 приводится к IPv4, отсутствующий адрес даёт пустую строку,
/// числа не зависят от языка сервера.
/// </summary>
public sealed class ConnectionTestFormatTests
{
    [Fact]
    public void FormatAddress_IPv4MappedToIPv6_ReturnsIPv4()
    {
        Assert.Equal("93.184.216.34", ConnectionTestFormat.FormatAddress(IPAddress.Parse("::ffff:93.184.216.34")));
    }

    [Fact]
    public void FormatAddress_IPv6AndMissing()
    {
        Assert.Equal("2001:db8::1", ConnectionTestFormat.FormatAddress(IPAddress.Parse("2001:db8::1")));
        Assert.Equal(string.Empty, ConnectionTestFormat.FormatAddress(null));
    }

    [Fact]
    public void Bodies_AreLines()
    {
        Assert.Equal("1633003341066\n93.184.216.34\n", ConnectionTestFormat.TimeBody(1633003341066, "93.184.216.34"));
        Assert.Equal("93.184.216.34\n", ConnectionTestFormat.IpBody("93.184.216.34"));
        Assert.Equal("\n", ConnectionTestFormat.IpBody(string.Empty));
    }

    [Fact]
    public void TimeBody_DoesNotDependOnCulture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");

            Assert.Equal("1633003341066\n93.184.216.34\n", ConnectionTestFormat.TimeBody(1633003341066, "93.184.216.34"));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void ToUnixMilliseconds_MatchesPlatform()
    {
        var now = DateTimeOffset.FromUnixTimeMilliseconds(1633003341066);

        Assert.Equal(1633003341066, ConnectionTestFormat.ToUnixMilliseconds(now));
    }
}
