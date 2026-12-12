using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки ReplaceURL протокола защищённого соединения: новая станция заменяет старую
/// с тем же адресом, набор станций пересобирается по одному адресу.
/// </summary>
public class SecureConnectionReplaceUrlTests
{
    private const uint Replace = SecureConnectionHandler.ReplaceUrlMethod;

    [Fact]
    public async Task ReplaceUrl_ReplacesStationWithSameAddress()
    {
        await using var harness = new ConnectionHarness();
        var connection = await SecureConnectionTestSupport.OpenAsync(harness);
        var handler = SecureConnectionTestSupport.CreateHandler();
        await RegisterLocalAndPublicAsync(connection, handler);

        // После обхода NAT клиент повторно присылает локальный адрес с новым портом.
        var replacement = SecureConnectionTestSupport.Station(SecureConnectionTestSupport.LocalAddress, 6000);
        replacement.SetInt("CID", 77);

        var response = await SecureConnectionTestSupport.InvokeAsync(
            connection, handler, Replace,
            SecureConnectionTestSupport.ReplaceBody(
                SecureConnectionTestSupport.Station(SecureConnectionTestSupport.LocalAddress, 5000), replacement));

        // Ответ на ReplaceURL пустой.
        Assert.False(response.IsError);
        Assert.True(response.Body.IsEmpty);

        var stations = connection.Stations.All();
        Assert.Equal(2, stations.Count);
        Assert.Equal(6000, stations[0].GetInt("port"));
        Assert.Equal(77, stations[0].GetInt("CID"));
        Assert.Equal(TicketTestData.UserPid.ToString(), stations[0].Get("PID"));

        // Публичная станция не затронута.
        Assert.Equal(SecureConnectionTestSupport.PublicAddress, stations[1].Get("address"));
        Assert.Equal(5001, stations[1].GetInt("port"));
    }

    [Fact]
    public async Task ReplaceUrl_WithNewAddress_AppendsStation()
    {
        await using var harness = new ConnectionHarness();
        var connection = await SecureConnectionTestSupport.OpenAsync(harness);
        var handler = SecureConnectionTestSupport.CreateHandler();
        await RegisterLocalAndPublicAsync(connection, handler);

        // Новый адрес из подсети для документации: вторая локальная сеть игрока.
        const string secondLocal = "192.168.20.8";
        var replacement = SecureConnectionTestSupport.Station(secondLocal, 6000);

        await SecureConnectionTestSupport.InvokeAsync(
            connection, handler, Replace, SecureConnectionTestSupport.ReplaceBody(new StationUrl(), replacement));

        var stations = connection.Stations.All();
        Assert.Equal(3, stations.Count);

        // Существующие станции держат свой порядок, новая дописывается в конец.
        Assert.Equal(SecureConnectionTestSupport.LocalAddress, stations[0].Get("address"));
        Assert.Equal(SecureConnectionTestSupport.PublicAddress, stations[1].Get("address"));
        Assert.Equal(secondLocal, stations[2].Get("address"));
        Assert.Equal(TicketTestData.UserPid.ToString(), stations[2].Get("PID"));
    }

    [Fact]
    public async Task ReplaceUrl_WithoutRegister_StoresReplacement()
    {
        await using var harness = new ConnectionHarness();
        var connection = await SecureConnectionTestSupport.OpenAsync(harness);
        var handler = SecureConnectionTestSupport.CreateHandler();
        var replacement = SecureConnectionTestSupport.Station(SecureConnectionTestSupport.LocalAddress, 6000);

        var response = await SecureConnectionTestSupport.InvokeAsync(
            connection, handler, Replace,
            SecureConnectionTestSupport.ReplaceBody(SecureConnectionTestSupport.Station(SecureConnectionTestSupport.PublicAddress, 1), replacement));

        Assert.False(response.IsError);
        var station = Assert.Single(connection.Stations.All());
        Assert.Equal(6000, station.GetInt("port"));
        Assert.Equal(TicketTestData.UserPid.ToString(), station.Get("PID"));
    }

    [Fact]
    public async Task ReplaceUrl_ReplacesPublicStationByAddress()
    {
        await using var harness = new ConnectionHarness();
        var connection = await SecureConnectionTestSupport.OpenAsync(harness);
        var handler = SecureConnectionTestSupport.CreateHandler();
        await RegisterLocalAndPublicAsync(connection, handler);

        // Публичный адрес сменился: новая станция с тем же адресом выигрывает.
        var replacement = SecureConnectionTestSupport.Station(SecureConnectionTestSupport.PublicAddress, 7000);

        await SecureConnectionTestSupport.InvokeAsync(
            connection, handler, Replace,
            SecureConnectionTestSupport.ReplaceBody(new StationUrl(), replacement));

        var stations = connection.Stations.All();
        Assert.Equal(2, stations.Count);
        Assert.Equal(SecureConnectionTestSupport.PublicAddress, stations[1].Get("address"));
        Assert.Equal(7000, stations[1].GetInt("port"));
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 0x03, 0x00, 0x61 })]
    public async Task ReplaceUrl_BrokenBody_RespondsInvalidArgument(byte[] body)
    {
        await using var harness = new ConnectionHarness();
        var connection = await SecureConnectionTestSupport.OpenAsync(harness);
        var handler = SecureConnectionTestSupport.CreateHandler();
        await RegisterLocalAndPublicAsync(connection, handler);
        var before = connection.Stations.All().Select(station => station.ToString()).ToArray();

        var response = await SecureConnectionTestSupport.InvokeAsync(connection, handler, Replace, body);

        Assert.True(response.IsError);
        Assert.Equal(ResultCodes.CoreInvalidArgument | NexResult.ErrorMask, response.Result);

        // Станции не изменились.
        Assert.Equal(before, connection.Stations.All().Select(station => station.ToString()).ToArray());
    }

    private static async Task RegisterLocalAndPublicAsync(NexConnection connection, SecureConnectionHandler handler)
    {
        await SecureConnectionTestSupport.InvokeAsync(
            connection, handler, SecureConnectionHandler.RegisterMethod,
            SecureConnectionTestSupport.RegisterBody(
                SecureConnectionTestSupport.Station(SecureConnectionTestSupport.LocalAddress, 5000),
                SecureConnectionTestSupport.Station(SecureConnectionTestSupport.PublicAddress, 5001)));
    }
}
