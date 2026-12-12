using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки выбора локальной и публичной станции по адресу и признака локального адреса.
/// От выбора зависит, какие адреса получат другие игроки.
/// </summary>
public class StationSelectorTests
{
    [Theory]
    [InlineData("192.168.1.64", true)]
    [InlineData("10.0.0.200", true)]
    [InlineData("172.16.0.1", true)]
    [InlineData("172.31.255.254", true)]
    [InlineData("172.15.0.1", false)]
    [InlineData("172.32.0.1", false)]
    [InlineData("100.64.0.1", true)]
    [InlineData("100.127.255.254", true)]
    [InlineData("100.63.255.254", false)]
    [InlineData("100.128.0.1", false)]
    [InlineData("127.0.0.1", true)]
    [InlineData("169.254.1.1", true)]
    [InlineData("::1", true)]
    [InlineData("fe80::1", true)]
    [InlineData("fd00::1", true)]
    [InlineData("2001:db8::1", false)]
    [InlineData("::ffff:192.168.1.1", true)]
    [InlineData("::ffff:203.0.113.9", false)]
    [InlineData("203.0.113.9", false)]
    [InlineData("198.51.100.23", false)]
    [InlineData("", false)]
    [InlineData("not-an-address", false)]
    public void IsLocal_ChecksRealRanges(string address, bool expected)
    {
        Assert.Equal(expected, StationSelector.IsLocal(address));
    }

    [Fact]
    public void IsLocal_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => StationSelector.IsLocal(null!));
    }

    [Fact]
    public void Select_PicksByAddressNotByFlag()
    {
        // Клиент прислал оба адреса без флага Public.
        var local = SecureConnectionTestSupport.Station(SecureConnectionTestSupport.LocalAddress, 1);
        var publicStation = SecureConnectionTestSupport.Station(SecureConnectionTestSupport.PublicAddress, 2);

        var (selectedLocal, selectedPublic) = StationSelector.Select([publicStation, local]);

        Assert.Same(local, selectedLocal);
        Assert.Same(publicStation, selectedPublic);
    }

    [Fact]
    public void Select_KeepsFirstOfEachKind()
    {
        var firstLocal = SecureConnectionTestSupport.Station("10.0.0.1", 1);
        var secondLocal = SecureConnectionTestSupport.Station("10.0.0.2", 2);
        var firstPublic = SecureConnectionTestSupport.Station("203.0.113.1", 3);
        var secondPublic = SecureConnectionTestSupport.Station("203.0.113.2", 4);

        var (local, publicStation) = StationSelector.Select([secondLocal, firstPublic, firstLocal, secondPublic]);

        Assert.Same(secondLocal, local);
        Assert.Same(firstPublic, publicStation);
    }

    [Fact]
    public void Select_WithoutLocalAddress_FallsBackToStationWithoutPublicFlag()
    {
        var flagged = SecureConnectionTestSupport.Station("203.0.113.1", 1, type: 2);
        var unflagged = SecureConnectionTestSupport.Station("203.0.113.2", 2);

        var (local, publicStation) = StationSelector.Select([flagged, unflagged]);

        Assert.Same(unflagged, local);
        Assert.Same(flagged, publicStation);
    }

    [Fact]
    public void Select_OnlyFlaggedStations_TakesFirstAsLocal()
    {
        var first = SecureConnectionTestSupport.Station("203.0.113.1", 1, type: 2);
        var second = SecureConnectionTestSupport.Station("203.0.113.2", 2, type: 2);

        var (local, publicStation) = StationSelector.Select([first, second]);

        Assert.Same(first, local);
        Assert.Same(first, publicStation);
    }

    [Fact]
    public void Select_SkipsStationsWithoutAddress()
    {
        var noAddress = new StationUrl("prudps");
        noAddress.SetInt("port", 1);
        var withAddress = SecureConnectionTestSupport.Station(SecureConnectionTestSupport.PublicAddress, 2);

        var (local, publicStation) = StationSelector.Select([noAddress, withAddress]);

        Assert.Same(withAddress, publicStation);
        Assert.Same(noAddress, local);
    }

    [Fact]
    public void Select_EmptyList_ReturnsNothing()
    {
        var (local, publicStation) = StationSelector.Select([]);

        Assert.Null(local);
        Assert.Null(publicStation);
    }

    [Fact]
    public void Select_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => StationSelector.Select(null!));
    }
}
