using System.Net;
using RunX.Admin.Domain;

namespace RunX.AdminTests;

/// <summary>
/// Проверки минимизации IP-адреса: последний октет IPv4 обнуляется, IPv6 обрезается до /64,
/// отсутствие адреса не считается ошибкой.
/// </summary>
public sealed class IpMinimizerTests
{
    [Theory]
    [InlineData("192.0.2.57", "192.0.2.0")]
    [InlineData("10.1.2.3", "10.1.2.0")]
    [InlineData("0.0.0.0", "0.0.0.0")]
    public void Minimize_ZeroesLastOctetOfIPv4(string address, string expected)
    {
        Assert.Equal(expected, IpMinimizer.Minimize(IPAddress.Parse(address)));
    }

    [Fact]
    public void Minimize_TruncatesIPv6To64Bits()
    {
        var minimized = IpMinimizer.Minimize(IPAddress.Parse("2001:db8:1234:5678:9abc:def0:1234:5678"));

        Assert.Equal("2001:db8:1234:5678::/64", minimized);
        Assert.DoesNotContain("9abc", minimized, StringComparison.Ordinal);
    }

    [Fact]
    public void Minimize_UnmapsIPv4MappedIPv6()
    {
        Assert.Equal("203.0.113.0", IpMinimizer.Minimize(IPAddress.Parse("::ffff:203.0.113.9")));
    }

    [Fact]
    public void Minimize_ReturnsUnknownForMissingAddress()
    {
        Assert.Equal(IpMinimizer.Unknown, IpMinimizer.Minimize(null));
    }

    [Fact]
    public void FromPrincipal_UsesMinimizedAddressAndName()
    {
        var principal = new System.Security.Claims.ClaimsPrincipal(
            new System.Security.Claims.ClaimsIdentity([new System.Security.Claims.Claim("name", "tester")], "test", "name", null));

        var actor = AdminActor.FromPrincipal(principal, IPAddress.Parse("198.51.100.7"));

        Assert.Equal("tester", actor.Name);
        Assert.Equal("198.51.100.0", actor.IpPrefix);
    }
}
