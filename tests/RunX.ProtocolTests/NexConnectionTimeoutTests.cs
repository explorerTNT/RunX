using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки таймаутов соединения: рукопожатие, простой без пакетов и обрыв транспорта.
/// </summary>
public class NexConnectionTimeoutTests
{
    [Fact]
    public async Task HandshakeTimeout_ClosesConnectionThatNeverCompletesHandshake()
    {
        await using var harness = new ConnectionHarness(() => new NexServerOptions { HandshakeTimeout = TimeSpan.FromSeconds(3) });
        var hooks = 0;
        harness.Server.OnConnect = _ => hooks++;
        harness.Server.OnDisconnect = _ => hooks++;
        var connection = await harness.OpenAsync();

        for (var tick = 0; tick < 3; tick++)
        {
            await harness.TickAsync();
        }

        await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(NexCloseReason.HandshakeTimeout, connection.CloseReason);
        Assert.Equal(1, harness.TransportOf(connection).CloseCount);

        // Хуки не установившегося соединения не вызываются.
        Assert.Equal(0, hooks);
        Assert.Equal(0, harness.Server.ConnectionCount);
    }

    [Fact]
    public async Task HandshakeTimeout_IsNotProlongedByRepeatedSyn()
    {
        await using var harness = new ConnectionHarness(() => new NexServerOptions { HandshakeTimeout = TimeSpan.FromSeconds(3) });
        var connection = await harness.OpenAsync();

        for (var tick = 0; tick < 3; tick++)
        {
            await harness.TickAsync();
            await harness.SendAsync(PrudpTestData.Syn());
        }

        await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(NexCloseReason.HandshakeTimeout, connection.CloseReason);
        Assert.Equal(2, harness.Sent.Count);
    }

    [Fact]
    public async Task IdleTimeout_ClosesSilentConnection()
    {
        await using var harness = new ConnectionHarness(() => new NexServerOptions { IdleTimeout = TimeSpan.FromSeconds(5) });
        var connection = await harness.OpenConnectedAsync();

        for (var tick = 0; tick < 4; tick++)
        {
            await harness.TickAsync();
        }

        Assert.Equal(NexConnectionState.Connected, connection.State);

        await harness.TickAsync();
        await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(NexCloseReason.IdleTimeout, connection.CloseReason);
    }

    [Fact]
    public async Task IdleTimeout_InboundPacketRestartsCountdown()
    {
        await using var harness = new ConnectionHarness(() => new NexServerOptions { IdleTimeout = TimeSpan.FromSeconds(5) });
        var connection = await harness.OpenConnectedAsync();

        for (var tick = 0; tick < 3; tick++)
        {
            await harness.TickAsync();
        }

        await harness.SendAsync(PrudpTestData.Ping(1));

        for (var tick = 0; tick < 3; tick++)
        {
            await harness.TickAsync();
        }

        Assert.Equal(NexConnectionState.Connected, connection.State);

        for (var tick = 0; tick < 2; tick++)
        {
            await harness.TickAsync();
        }

        await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(NexCloseReason.IdleTimeout, connection.CloseReason);
    }

    [Fact]
    public async Task TransportClosed_FinalizesConnection()
    {
        await using var harness = new ConnectionHarness();
        var disconnects = 0;
        harness.Server.OnDisconnect = _ => disconnects++;
        var connection = await harness.OpenConnectedAsync();

        harness.TransportOf(connection).Close();
        await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(NexCloseReason.TransportClosed, connection.CloseReason);
        Assert.Equal(1, disconnects);
        Assert.Equal(0, harness.Server.ConnectionCount);
    }

}
