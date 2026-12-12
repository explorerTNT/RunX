using System.Net;
using RunX.Protocol.Adapters;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки доверенной сети прокси: разбор адреса и подсети, вхождение адреса и допустимые
/// значения префикса.
/// </summary>
public class TrustedProxyNetworkTests
{
    [Fact]
    public void Parse_SingleAddress_MatchesOnlyIt()
    {
        var network = TrustedProxyNetwork.Parse("192.0.2.10");

        Assert.Equal(32, network.PrefixLength);
        Assert.True(network.Contains(IPAddress.Parse("192.0.2.10")));
        Assert.False(network.Contains(IPAddress.Parse("192.0.2.11")));
    }

    [Fact]
    public void Parse_Subnet_MatchesPrefix()
    {
        var network = TrustedProxyNetwork.Parse("10.0.0.0/8");

        Assert.Equal(8, network.PrefixLength);
        Assert.True(network.Contains(IPAddress.Parse("10.255.1.2")));
        Assert.False(network.Contains(IPAddress.Parse("11.0.0.1")));
    }

    [Fact]
    public void Parse_SubnetWithOddPrefix_MatchesBits()
    {
        var network = TrustedProxyNetwork.Parse("192.0.2.0/25");

        Assert.True(network.Contains(IPAddress.Parse("192.0.2.127")));
        Assert.False(network.Contains(IPAddress.Parse("192.0.2.128")));
    }

    [Fact]
    public void Parse_Ipv6Subnet_MatchesPrefix()
    {
        var network = TrustedProxyNetwork.Parse("2001:db8::/32");

        Assert.True(network.Contains(IPAddress.Parse("2001:db8::1")));
        Assert.False(network.Contains(IPAddress.Parse("2001:db9::1")));
    }

    [Fact]
    public void Parse_ZeroPrefix_MatchesWholeFamily()
    {
        var network = TrustedProxyNetwork.Parse("0.0.0.0/0");

        Assert.True(network.Contains(IPAddress.Parse("203.0.113.7")));
        Assert.False(network.Contains(IPAddress.Parse("2001:db8::1")));
    }

    [Fact]
    public void Contains_MappedIpv4Address_IsTreatedAsIpv4()
    {
        var network = TrustedProxyNetwork.Parse("10.0.0.0/8");
        var mapped = IPAddress.Parse("10.1.2.3").MapToIPv6();

        Assert.True(network.Contains(mapped));
    }

    [Fact]
    public void Contains_OtherAddressFamily_IsFalse()
    {
        var network = TrustedProxyNetwork.Parse("192.0.2.10");

        Assert.False(network.Contains(IPAddress.Parse("2001:db8::1")));
    }

    [Theory]
    [InlineData("not-an-address")]
    [InlineData("")]
    [InlineData("10.0.0.1/33")]
    [InlineData("10.0.0.1/-1")]
    [InlineData("10.0.0.1/x")]
    [InlineData("2001:db8::/129")]
    public void Parse_InvalidValue_Throws(string value)
    {
        Assert.Throws<FormatException>(() => TrustedProxyNetwork.Parse(value));
    }

    [Fact]
    public void Normalize_MappedAddress_ReturnsIpv4()
    {
        var normalized = TrustedProxyNetwork.Normalize(IPAddress.Parse("10.1.2.3").MapToIPv6());

        Assert.Equal(IPAddress.Parse("10.1.2.3"), normalized);
    }
}
