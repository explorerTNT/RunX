using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки Register и RegisterEx протокола защищённого соединения: станции клиента
/// дополняются PID и номером соединения, публичная станция получается заданной формы.
/// </summary>
public class SecureConnectionRegisterTests
{
    private const uint Register = SecureConnectionHandler.RegisterMethod;

    [Theory]
    [InlineData(SecureConnectionHandler.RegisterMethod)]
    [InlineData(SecureConnectionHandler.RegisterExMethod)]
    public async Task Register_WithLocalAndPublic_CompletesStationsAndReturnsPublic(uint method)
    {
        await using var harness = new ConnectionHarness();
        var connection = await SecureConnectionTestSupport.OpenAsync(harness);
        var handler = SecureConnectionTestSupport.CreateHandler(publicStationType: 3, includePublicAddress: true);
        var local = SecureConnectionTestSupport.Station(SecureConnectionTestSupport.LocalAddress, 5000);
        var publicStation = SecureConnectionTestSupport.Station(SecureConnectionTestSupport.PublicAddress, 5001);

        var response = await SecureConnectionTestSupport.InvokeAsync(
            connection, handler, method, SecureConnectionTestSupport.RegisterBody(local, publicStation));

        Assert.False(response.IsError);
        Assert.Equal(method, response.Method);
        var (result, connectionId, urlPublic) = SecureConnectionTestSupport.ReadRegisterReply(response);
        Assert.Equal(ResultCodes.CoreSuccess, result);
        Assert.Equal(connection.Id, connectionId);

        // Станции выбираются по адресу, а не по флагу Public: оба адреса пришли без флага.
        Assert.Equal(SecureConnectionTestSupport.PublicAddress, urlPublic.Get("address"));
        Assert.Equal(5001, urlPublic.GetInt("port"));
        Assert.Equal(1, urlPublic.GetInt("sid"));
        Assert.Equal(3, urlPublic.GetInt("type"));
        Assert.Equal(TicketTestData.UserPid.ToString(), urlPublic.Get("PID"));
        Assert.Equal(connection.Id.ToString(), urlPublic.Get("RVCID"));

        // Pa повторяет адрес локальной станции.
        Assert.Equal(SecureConnectionTestSupport.LocalAddress, urlPublic.Get("Pa"));

        // Порядок параметров клиента сохраняется, новые параметры дописываются в конец.
        Assert.Equal(
            $"prudp:/address=203.0.113.9;port=5001;sid=1;type=3;PID={TicketTestData.UserPid};RVCID={connection.Id}"
                + $";Pa={SecureConnectionTestSupport.LocalAddress}",
            urlPublic.ToString());

        var stations = connection.Stations.All();
        Assert.Equal(2, stations.Count);
        Assert.Equal(urlPublic.ToString(), stations[1].ToString());
        Assert.Equal(SecureConnectionTestSupport.LocalAddress, stations[0].Get("address"));
        Assert.Equal(TicketTestData.UserPid.ToString(), stations[0].Get("PID"));
        Assert.Equal(connection.Id.ToString(), stations[0].Get("RVCID"));
        Assert.False(stations[0].Has("Pa"));
    }

    [Fact]
    public async Task Register_WithoutPublicAddressOption_LeavesPaOut()
    {
        await using var harness = new ConnectionHarness();
        var connection = await SecureConnectionTestSupport.OpenAsync(harness);
        var handler = SecureConnectionTestSupport.CreateHandler(publicStationType: 7, includePublicAddress: false);
        var body = SecureConnectionTestSupport.RegisterBody(
            SecureConnectionTestSupport.Station(SecureConnectionTestSupport.LocalAddress, 5000),
            SecureConnectionTestSupport.Station(SecureConnectionTestSupport.PublicAddress, 5001));

        var response = await SecureConnectionTestSupport.InvokeAsync(connection, handler, Register, body);

        var (_, _, urlPublic) = SecureConnectionTestSupport.ReadRegisterReply(response);

        Assert.Equal(7, urlPublic.GetInt("type"));
        Assert.False(urlPublic.Has("Pa"));
    }

    [Fact]
    public async Task Register_WithOnlyLocal_DerivesPublicFromTransport()
    {
        await using var harness = new ConnectionHarness();
        var connection = await SecureConnectionTestSupport.OpenAsync(harness, SecureConnectionTestSupport.TransportEndPoint);
        var handler = SecureConnectionTestSupport.CreateHandler();
        var local = SecureConnectionTestSupport.Station(SecureConnectionTestSupport.LocalAddress, 5000);

        var response = await SecureConnectionTestSupport.InvokeAsync(
            connection, handler, Register, SecureConnectionTestSupport.RegisterBody(local));

        var (result, _, urlPublic) = SecureConnectionTestSupport.ReadRegisterReply(response);
        Assert.Equal(ResultCodes.CoreSuccess, result);

        // Построенная публичная станция копирует параметры локальной и направляется на адрес транспорта.
        var transportAddress = SecureConnectionTestSupport.TransportEndPoint.Address.ToString();
        Assert.Equal(transportAddress, urlPublic.Get("address"));
        Assert.Equal(SecureConnectionTestSupport.TransportEndPoint.Port, urlPublic.GetInt("port"));
        Assert.Equal(1, urlPublic.GetInt("sid"));
        Assert.Equal(3, urlPublic.GetInt("type"));

        // Для построенной публичной станции Pa это её новый адрес.
        Assert.Equal(transportAddress, urlPublic.Get("Pa"));

        // Локальная станция остаётся адресом локальной сети.
        Assert.Equal(SecureConnectionTestSupport.LocalAddress, connection.Stations.All()[0].Get("address"));
        Assert.Equal(5000, connection.Stations.All()[0].GetInt("port"));
    }

    [Fact]
    public async Task Register_WithoutTransportAddress_KeepsLocalAddressInPublic()
    {
        await using var harness = new ConnectionHarness();
        var connection = await SecureConnectionTestSupport.OpenAsync(harness);
        var handler = SecureConnectionTestSupport.CreateHandler();
        var local = SecureConnectionTestSupport.Station(SecureConnectionTestSupport.LocalAddress, 5000);

        var response = await SecureConnectionTestSupport.InvokeAsync(
            connection, handler, Register, SecureConnectionTestSupport.RegisterBody(local));

        var (_, _, urlPublic) = SecureConnectionTestSupport.ReadRegisterReply(response);

        Assert.Equal(SecureConnectionTestSupport.LocalAddress, urlPublic.Get("address"));
        Assert.Equal(5000, urlPublic.GetInt("port"));
        Assert.Equal(SecureConnectionTestSupport.LocalAddress, urlPublic.Get("Pa"));
    }

    [Fact]
    public async Task Register_EmptyList_CreatesDefaultStations()
    {
        await using var harness = new ConnectionHarness();
        var connection = await SecureConnectionTestSupport.OpenAsync(harness);
        var handler = SecureConnectionTestSupport.CreateHandler();

        var response = await SecureConnectionTestSupport.InvokeAsync(
            connection, handler, Register, SecureConnectionTestSupport.RegisterBody());

        var (result, connectionId, urlPublic) = SecureConnectionTestSupport.ReadRegisterReply(response);
        Assert.Equal(ResultCodes.CoreSuccess, result);
        Assert.Equal(connection.Id, connectionId);
        Assert.Equal($"prudp:/PID={TicketTestData.UserPid};RVCID={connection.Id};type=3", urlPublic.ToString());
        Assert.Equal(2, connection.Stations.Count);
    }

    [Fact]
    public async Task Register_TooManyUrls_RespondsInvalidArgument()
    {
        await using var harness = new ConnectionHarness();
        var connection = await SecureConnectionTestSupport.OpenAsync(harness);
        var handler = SecureConnectionTestSupport.CreateHandler(maxStationUrls: 2);
        var body = SecureConnectionTestSupport.RegisterBody(new StationUrl(), new StationUrl(), new StationUrl());

        var response = await SecureConnectionTestSupport.InvokeAsync(connection, handler, Register, body);

        Assert.True(response.IsError);
        Assert.Equal(ResultCodes.CoreInvalidArgument | NexResult.ErrorMask, response.Result);
        Assert.Equal(0, connection.Stations.Count);
    }

    [Theory]
    [InlineData(new byte[] { 0x02, 0x00, 0x00 })]
    [InlineData(new byte[] { 0x01, 0x00, 0x00, 0x00, 0x10, 0x00 })]
    public async Task Register_BrokenBody_RespondsInvalidArgument(byte[] body)
    {
        await using var harness = new ConnectionHarness();
        var connection = await SecureConnectionTestSupport.OpenAsync(harness);
        var handler = SecureConnectionTestSupport.CreateHandler();

        var response = await SecureConnectionTestSupport.InvokeAsync(connection, handler, Register, body);

        Assert.True(response.IsError);
        Assert.Equal(ResultCodes.CoreInvalidArgument | NexResult.ErrorMask, response.Result);
        Assert.Equal(0, connection.Stations.Count);
    }

    [Fact]
    public async Task Register_UnknownMethod_RespondsNotImplemented()
    {
        await using var harness = new ConnectionHarness();
        var connection = await SecureConnectionTestSupport.OpenAsync(harness);
        var handler = SecureConnectionTestSupport.CreateHandler();

        var response = await SecureConnectionTestSupport.InvokeAsync(connection, handler, 99, ReadOnlyMemory<byte>.Empty);

        Assert.True(response.IsError);
        Assert.Equal(ResultCodes.CoreNotImplemented | NexResult.ErrorMask, response.Result);
    }

    [Fact]
    public async Task Register_NeverWritesStationAddressesToLog()
    {
        await using var harness = new ConnectionHarness();
        var connection = await SecureConnectionTestSupport.OpenAsync(harness, SecureConnectionTestSupport.TransportEndPoint);
        var handler = SecureConnectionTestSupport.CreateHandler();

        await SecureConnectionTestSupport.InvokeAsync(
            connection, handler, Register,
            SecureConnectionTestSupport.RegisterBody(
                SecureConnectionTestSupport.Station(SecureConnectionTestSupport.LocalAddress, 5000),
                SecureConnectionTestSupport.Station(SecureConnectionTestSupport.PublicAddress, 5001)));

        // Адреса игрока потенциально персональные данные: в журнале их нет.
        Assert.DoesNotContain(SecureConnectionTestSupport.LocalAddress, harness.Log.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(SecureConnectionTestSupport.PublicAddress, harness.Log.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(
            SecureConnectionTestSupport.TransportEndPoint.Address.ToString(), harness.Log.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_InvalidArguments_Throw()
    {
        var streams = TestSupport.Services.Streams;
        var options = new SecureConnectionOptions { PublicStationType = 3, IncludePublicAddress = true };

        Assert.Throws<ArgumentNullException>(() => new SecureConnectionHandler(null!, options));
        Assert.Throws<ArgumentNullException>(() => new SecureConnectionHandler(streams, null!));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SecureConnectionHandler(
                streams,
                new SecureConnectionOptions { PublicStationType = 3, IncludePublicAddress = true, MaxStationUrls = 0 }));
    }
}
