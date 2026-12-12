using RunX.IntegrationTests.Support;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests;

/// <summary>
/// Сквозные проверки протокола защищённого соединения на настоящем транспорте: Register,
/// RegisterEx и ReplaceURL для клиента, подключившегося с билетом.
/// </summary>
public class SecureConnectionTests
{
    private const uint Register = SecureConnectionHandler.RegisterMethod;

    private const string LocalAddress = "192.168.10.7";

    private const string PublicAddress = "203.0.113.9";

    [Theory]
    [InlineData(SecureConnectionHandler.RegisterMethod)]
    [InlineData(SecureConnectionHandler.RegisterExMethod)]
    public async Task Register_ReturnsCompletedPublicStation(uint method)
    {
        var ticket = await TicketClient.IssueAsync();
        await using var secure = await TicketTestSupport.StartSecureAsync();
        using var client = await TicketClient.ConnectSecureAsync(secure, ticket);

        var result = await client.CallAsync(
            1,
            RmcMessage.CreateRequest(
                secure.Services.Settings, ProtocolIds.SecureConnection, method, 3,
                RegisterBody(secure, Station(LocalAddress, 5000), Station(PublicAddress, 5001))));

        Assert.Null(result.ParseError);
        var reader = secure.Services.Streams.CreateReader(result.Response!.Body, secure.Services.Settings);
        Assert.Equal(ResultCodes.CoreSuccess, reader.ReadU32());
        var connectionId = reader.ReadU32();
        var urlPublic = reader.ReadStationUrl();
        Assert.False(reader.HasError);

        // Публичная станция дополнена PID, номером соединения и типом, Pa ведёт на локальную.
        Assert.Equal(PublicAddress, urlPublic.Get("address"));
        Assert.Equal(5001, urlPublic.GetInt("port"));
        Assert.Equal(TicketTestSupport.PublicStationType, urlPublic.GetInt("type"));
        Assert.Equal(TicketTestSupport.UserPid.ToString(), urlPublic.Get("PID"));
        Assert.Equal(connectionId.ToString(), urlPublic.Get("RVCID"));
        Assert.Equal(LocalAddress, urlPublic.Get("Pa"));

        var connection = Assert.Single(secure.Server.Connections);
        Assert.Equal(connection.Id, connectionId);
        Assert.Equal(2, connection.Stations.Count);
        Assert.Equal(urlPublic.ToString(), connection.Stations.All()[1].ToString());
    }

    [Fact]
    public async Task Register_WithOnlyLocalAddress_DerivesPublicStationFromTransport()
    {
        var ticket = await TicketClient.IssueAsync();
        await using var secure = await TicketTestSupport.StartSecureAsync();
        using var client = await TicketClient.ConnectSecureAsync(secure, ticket);

        var result = await client.CallAsync(
            1,
            RmcMessage.CreateRequest(
                secure.Services.Settings, ProtocolIds.SecureConnection, Register, 3,
                RegisterBody(secure, Station(LocalAddress, 5000))));

        var reader = secure.Services.Streams.CreateReader(result.Response!.Body, secure.Services.Settings);
        _ = reader.ReadU32();
        _ = reader.ReadU32();
        var urlPublic = reader.ReadStationUrl();

        // Транспорт видит клиента на петле: построенная публичная станция направлена туда.
        Assert.Equal("127.0.0.1", urlPublic.Get("address"));
        Assert.NotEqual(0, urlPublic.GetInt("port"));
        Assert.Equal("127.0.0.1", urlPublic.Get("Pa"));

        var stations = Assert.Single(secure.Server.Connections).Stations.All();
        Assert.Equal(LocalAddress, stations[0].Get("address"));
        Assert.Equal(5000, stations[0].GetInt("port"));
    }

    [Fact]
    public async Task ReplaceUrl_ReplacesStationWithSameAddress()
    {
        var ticket = await TicketClient.IssueAsync();
        await using var secure = await TicketTestSupport.StartSecureAsync();
        using var client = await TicketClient.ConnectSecureAsync(secure, ticket);
        await client.CallAsync(
            1,
            RmcMessage.CreateRequest(
                secure.Services.Settings, ProtocolIds.SecureConnection, Register, 3,
                RegisterBody(secure, Station(LocalAddress, 5000), Station(PublicAddress, 5001))));

        // После обхода NAT клиент повторно присылает локальный адрес с новым портом.
        var result = await client.CallAsync(
            2,
            RmcMessage.CreateRequest(
                secure.Services.Settings, ProtocolIds.SecureConnection, SecureConnectionHandler.ReplaceUrlMethod, 4,
                ReplaceBody(secure, Station(LocalAddress, 5000), Station(LocalAddress, 6000))));

        // Ответ на ReplaceURL пустой.
        Assert.Null(result.ParseError);
        Assert.False(result.Response!.IsError);
        Assert.Empty(result.Response.Body.ToArray());

        var stations = Assert.Single(secure.Server.Connections).Stations.All();
        Assert.Equal(2, stations.Count);
        Assert.Equal(6000, stations[0].GetInt("port"));
        Assert.Equal(TicketTestSupport.UserPid.ToString(), stations[0].Get("PID"));
        Assert.Equal(PublicAddress, stations[1].Get("address"));
    }

    [Theory]
    [InlineData(SecureConnectionHandler.RegisterMethod, new byte[] { 0x01, 0x00, 0x00, 0x00, 0x10, 0x00 })]
    [InlineData(SecureConnectionHandler.ReplaceUrlMethod, new byte[] { 0x03, 0x00, 0x61 })]
    public async Task BrokenBody_IsAnsweredWithInvalidArgument(uint method, byte[] body)
    {
        var ticket = await TicketClient.IssueAsync();
        await using var secure = await TicketTestSupport.StartSecureAsync();
        using var client = await TicketClient.ConnectSecureAsync(secure, ticket);

        // В теле объявлена строка, которая не поместилась: сервер отвечает ошибкой аргумента,
        // а не успехом с пустыми станциями.
        var result = await client.CallAsync(
            1, RmcMessage.CreateRequest(secure.Services.Settings, ProtocolIds.SecureConnection, method, 5, body));

        Assert.Null(result.ParseError);
        Assert.True(result.Response!.IsError);
        Assert.Equal(ResultCodes.CoreInvalidArgument | NexResult.ErrorMask, result.Response.Result);
        Assert.Equal(5u, result.Response.CallId);
        Assert.Equal(0, Assert.Single(secure.Server.Connections).Stations.Count);
    }

    private static StationUrl Station(string address, int port)
    {
        var url = new StationUrl();
        url.Set("address", address);
        url.SetInt("port", port);
        return url;
    }

    private static byte[] RegisterBody(IntegrationHarness harness, params StationUrl[] urls)
    {
        var writer = harness.Services.Streams.CreateWriter(harness.Services.Settings);
        writer.WriteList(urls, static (output, url) => output.WriteStationUrl(url));
        return writer.ToArray();
    }

    private static byte[] ReplaceBody(IntegrationHarness harness, StationUrl target, StationUrl replacement)
    {
        var writer = harness.Services.Streams.CreateWriter(harness.Services.Settings);
        writer.WriteStationUrl(target);
        writer.WriteStationUrl(replacement);
        return writer.ToArray();
    }
}
