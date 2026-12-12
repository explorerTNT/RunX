using RunX.Protocol;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки сервера: создание, запуск и остановка, предел числа соединений и принудительное отключение.
/// </summary>
public class NexServerTests
{
    [Fact]
    public void Constructor_NullArgument_Throws()
    {
        var services = TestSupport.Services;
        var options = new NexServerOptions();
        ITicketValidator tickets = new InsecureTicketValidator();
        IProtocolLog log = new NullProtocolLog();
        IProtocolClock clock = new ManualClock();

        Assert.Throws<ArgumentNullException>(() => new NexServer(null!, options, tickets, log, clock));
        Assert.Throws<ArgumentNullException>(() => new NexServer(services, null!, tickets, log, clock));
        Assert.Throws<ArgumentNullException>(() => new NexServer(services, options, null!, log, clock));
        Assert.Throws<ArgumentNullException>(() => new NexServer(services, options, tickets, null!, clock));
        Assert.Throws<ArgumentNullException>(() => new NexServer(services, options, tickets, log, null!));
    }

    [Fact]
    public void Constructor_InvalidOptions_Throws()
    {
        Func<NexServerOptions>[] invalid =
        [
            () => new NexServerOptions { MaintenanceInterval = TimeSpan.Zero },
            () => new NexServerOptions { HandshakeTimeout = TimeSpan.FromSeconds(-1) },
            () => new NexServerOptions { IdleTimeout = TimeSpan.FromSeconds(-1) },
            () => new NexServerOptions { PingInterval = TimeSpan.FromSeconds(-1) },
            () => new NexServerOptions { RetransmitInterval = TimeSpan.Zero },
            () => new NexServerOptions { MaxRetransmissions = 0 },
            () => new NexServerOptions { MaxPendingPackets = 0 },
            () => new NexServerOptions { MaxIncomingMessageSize = 0 },
            () => new NexServerOptions { FragmentPacing = TimeSpan.FromSeconds(-1) },
            () => new NexServerOptions { MaxConnections = 0 },
        ];

        Assert.All(
            invalid,
            create => Assert.Throws<ArgumentOutOfRangeException>(
                () => new NexServer(
                    TestSupport.Services, create(), new InsecureTicketValidator(), new NullProtocolLog(), new ManualClock())));
    }

    [Fact]
    public void RegisterHandler_Null_Throws()
    {
        var server = CreateServer();

        Assert.Throws<ArgumentNullException>(() => server.RegisterHandler(1, null!));
    }

    [Fact]
    public async Task Accept_WithoutStart_Throws()
    {
        await using var server = CreateServer();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => server.AcceptAsync(new FakeTransportConnection(), CancellationToken.None));
    }

    [Fact]
    public async Task Start_Twice_Throws()
    {
        await using var server = CreateServer();
        await server.StartAsync(CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() => server.StartAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Start_AfterStop_RunsAgain()
    {
        await using var server = CreateServer();
        await server.StartAsync(CancellationToken.None);
        await server.StopAsync(CancellationToken.None);

        await server.StartAsync(CancellationToken.None);
        await server.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Stop_WithoutStart_DoesNothing()
    {
        await using var server = CreateServer();

        await server.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Stop_ClosesConnections()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();

        await harness.Server.StopAsync(CancellationToken.None);

        Assert.Equal(NexCloseReason.Shutdown, connection.CloseReason);
        Assert.Equal(0, harness.Server.ConnectionCount);
    }

    [Fact]
    public async Task Accept_WhenRegistryFull_ClosesTransport()
    {
        await using var harness = new ConnectionHarness(() => new NexServerOptions { MaxConnections = 1 });
        await harness.OpenAsync();
        var extra = new FakeTransportConnection();

        await harness.Server.AcceptAsync(extra, CancellationToken.None);

        Assert.Equal(1, extra.CloseCount);
        Assert.Equal(1, harness.Server.ConnectionCount);
        Assert.Contains(harness.Log.Entries, entry => entry.Level == ProtocolLogLevel.Warning);
    }

    [Fact]
    public async Task TryGetConnection_ReturnsLiveConnection()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();

        Assert.True(harness.Server.TryGetConnection(connection.Id, out var found));
        Assert.Same(connection, found);
        Assert.False(harness.Server.TryGetConnection(connection.Id + 1, out var missing));
        Assert.Null(missing);
    }

    [Fact]
    public async Task Kick_UnknownConnection_ReturnsFalse()
    {
        await using var server = CreateServer();
        await server.StartAsync(CancellationToken.None);

        Assert.False(server.Kick(123));
    }

    [Fact]
    public async Task Dispose_ThenStart_Throws()
    {
        var server = CreateServer();
        await server.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => server.StartAsync(CancellationToken.None));
    }

    private static NexServer CreateServer() =>
        ProtocolModule.CreateServer(
            TestSupport.Services, new NexServerOptions(), new InsecureTicketValidator(), new NullProtocolLog(), new ManualClock());
}
