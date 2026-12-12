using System.Net;
using RunX.Protocol;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки сборки сервера и транспорта фабрикой: адаптеры по умолчанию подключаются,
/// а неверные настройки отвергаются при создании.
/// </summary>
public class ProtocolModuleServerTests
{
    [Fact]
    public void CreateServer_ReturnsServerBoundToGivenPorts()
    {
        var clock = new ManualClock();
        var log = new CapturingLog();
        var tickets = new FakeTicketValidator();

        var server = ProtocolModule.CreateServer(TestSupport.Services, new NexServerOptions(), tickets, log, clock);

        Assert.IsType<NexServer>(server);
        Assert.Equal(0, server.ConnectionCount);
    }

    [Fact]
    public async Task CreateServer_WithoutClock_UsesSystemClock()
    {
        await using var server = ProtocolModule.CreateServer(
            TestSupport.Services, new NexServerOptions(), new InsecureTicketValidator(), new NullProtocolLog());

        await server.StartAsync(CancellationToken.None);
        await server.StopAsync(CancellationToken.None);
    }

    [Fact]
    public void CreateServer_NullArgument_Throws()
    {
        var services = TestSupport.Services;
        var options = new NexServerOptions();
        ITicketValidator tickets = new InsecureTicketValidator();
        IProtocolLog log = new NullProtocolLog();

        Assert.Throws<ArgumentNullException>(() => ProtocolModule.CreateServer(null!, options, tickets, log));
        Assert.Throws<ArgumentNullException>(() => ProtocolModule.CreateServer(services, null!, tickets, log));
        Assert.Throws<ArgumentNullException>(() => ProtocolModule.CreateServer(services, options, null!, log));
        Assert.Throws<ArgumentNullException>(() => ProtocolModule.CreateServer(services, options, tickets, null!));
    }

    [Fact]
    public void CreateWebSocketTransport_ReturnsWebSocketServer()
    {
        var transport = ProtocolModule.CreateWebSocketTransport(CreateOptions(), new NullProtocolLog());

        Assert.Null(Assert.IsType<WebSocketTransportServer>(transport).LocalEndPoint);
    }

    [Fact]
    public void CreateWebSocketTransport_InvalidProxyAddress_Throws()
    {
        var options = new WebSocketTransportOptions
        {
            EndPoint = new IPEndPoint(IPAddress.Loopback, 0),
            Certificate = TestCertificates.Create(),
            ProxyProtocol = new ProxyProtocolOptions { Enabled = true, TrustedProxies = ["not-an-address"] },
        };

        Assert.Throws<FormatException>(() => ProtocolModule.CreateWebSocketTransport(options, new NullProtocolLog()));
    }

    [Fact]
    public void CreateWebSocketTransport_InvalidTimeout_Throws()
    {
        var certificate = TestCertificates.Create();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => ProtocolModule.CreateWebSocketTransport(
                new WebSocketTransportOptions
                {
                    EndPoint = new IPEndPoint(IPAddress.Loopback, 0),
                    Certificate = certificate,
                    HandshakeTimeout = TimeSpan.Zero,
                },
                new NullProtocolLog()));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => ProtocolModule.CreateWebSocketTransport(
                new WebSocketTransportOptions
                {
                    EndPoint = new IPEndPoint(IPAddress.Loopback, 0),
                    Certificate = certificate,
                    SendTimeout = TimeSpan.Zero,
                },
                new NullProtocolLog()));
    }

    [Fact]
    public void CreateWebSocketTransport_NullArgument_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => ProtocolModule.CreateWebSocketTransport(null!, new NullProtocolLog()));
        Assert.Throws<ArgumentNullException>(() => ProtocolModule.CreateWebSocketTransport(CreateOptions(), null!));
    }

    private static WebSocketTransportOptions CreateOptions() => new()
    {
        EndPoint = new IPEndPoint(IPAddress.Loopback, 0),
        Certificate = TestCertificates.Create(),
    };
}
