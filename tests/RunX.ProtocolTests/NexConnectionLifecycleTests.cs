using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки жизненного цикла соединения: PING, DISCONNECT, идемпотентное закрытие
/// и принудительное отключение.
/// </summary>
public class NexConnectionLifecycleTests
{
    [Fact]
    public async Task Ping_FromClient_IsAcknowledged()
    {
        await using var harness = new ConnectionHarness();
        await harness.OpenConnectedAsync();
        var ping = PrudpTestData.Ping(0x0304);
        ping.FragmentId = 3;

        await harness.SendAsync(ping);

        var ack = harness.LastSent();
        Assert.Equal(PrudpPacketType.Ping, ack.Type);
        Assert.Equal(PrudpFlags.Ack, ack.Flags);
        Assert.Equal(0x0304, ack.PacketId);
        Assert.Equal(3, ack.FragmentId);
    }

    [Fact]
    public async Task Ping_AckFromClient_IsIgnored()
    {
        await using var harness = new ConnectionHarness();
        await harness.OpenConnectedAsync();

        await harness.SendAsync(PrudpTestData.Ping(1, PrudpFlags.Ack));

        Assert.Equal(2, harness.Sent.Count);
    }

    [Fact]
    public async Task Ping_ServerPingsConnectedClientAfterInterval()
    {
        await using var harness = new ConnectionHarness(
            () => new NexServerOptions { PingInterval = TimeSpan.FromSeconds(2), FragmentPacing = TimeSpan.Zero });
        await harness.OpenConnectedAsync();

        await harness.TickAsync();
        Assert.Equal(2, harness.Sent.Count);

        await harness.TickAsync();
        Assert.Equal(3, harness.Sent.Count);
        Assert.Equal(PrudpPacketType.Ping, harness.LastSent().Type);
        Assert.Equal(PrudpFlags.NeedAck, harness.LastSent().Flags);
        Assert.Equal(1, harness.LastSent().PacketId);

        await harness.TickAsync();
        Assert.Equal(3, harness.Sent.Count);

        await harness.TickAsync();
        Assert.Equal(4, harness.Sent.Count);
        Assert.Equal(2, harness.LastSent().PacketId);
    }

    [Fact]
    public async Task Ping_ServerDoesNotPingBeforeConnect()
    {
        await using var harness = new ConnectionHarness(() => new NexServerOptions { PingInterval = TimeSpan.FromSeconds(1) });
        await harness.OpenAsync();

        for (var tick = 0; tick < 3; tick++)
        {
            await harness.TickAsync();
        }

        Assert.Empty(harness.Sent);
    }

    [Fact]
    public async Task Disconnect_IsAcknowledgedAndClosesTransport()
    {
        await using var harness = new ConnectionHarness();
        var disconnects = 0;
        harness.Server.OnDisconnect = _ => disconnects++;
        var connection = await harness.OpenConnectedAsync();

        await harness.SendAsync(PrudpTestData.Disconnect(9));
        await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));

        var ack = harness.LastSent();
        Assert.Equal(PrudpPacketType.Disconnect, ack.Type);
        Assert.Equal(PrudpFlags.Ack, ack.Flags);
        Assert.Equal(9, ack.PacketId);
        Assert.Equal(NexCloseReason.ClientDisconnected, connection.CloseReason);
        Assert.Equal(1, harness.TransportOf(connection).CloseCount);
        Assert.Equal(1, disconnects);
        Assert.Equal(0, harness.Server.ConnectionCount);
    }

    [Fact]
    public async Task Disconnect_WithoutNeedAck_ClosesWithoutAck()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        var disconnect = PrudpTestData.Disconnect(1);
        disconnect.Flags = PrudpFlags.None;

        await harness.SendAsync(disconnect);
        await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(2, harness.Sent.Count);
        Assert.Equal(NexCloseReason.ClientDisconnected, connection.CloseReason);
        Assert.Equal(1, harness.TransportOf(connection).CloseCount);
    }

    [Fact]
    public async Task Close_IsIdempotent()
    {
        await using var harness = new ConnectionHarness();
        var disconnects = 0;
        harness.Server.OnDisconnect = _ => disconnects++;
        var connection = await harness.OpenConnectedAsync();

        connection.RequestClose(NexCloseReason.Kicked);
        connection.RequestClose(NexCloseReason.IdleTimeout);
        _ = harness.Server.Kick(connection.Id);
        await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));

        // Победает первая причина, транспорт и хук обрабатываются один раз.
        Assert.Equal(NexCloseReason.Kicked, connection.CloseReason);
        Assert.Equal(1, harness.TransportOf(connection).CloseCount);
        Assert.Equal(1, disconnects);
        Assert.Equal(0, harness.Server.ConnectionCount);
    }

    [Fact]
    public async Task Kick_ClosesEstablishedConnection()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();

        Assert.True(harness.Server.Kick(connection.Id));
        await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(NexCloseReason.Kicked, connection.CloseReason);
        Assert.False(harness.Server.Kick(connection.Id));
        Assert.Equal(0, harness.Server.ConnectionCount);
    }

}
