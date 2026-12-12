using RunX.IntegrationTests.Support;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;

namespace RunX.IntegrationTests;

/// <summary>
/// Сквозной сценарий «транспорт плюс соединение»: рукопожатие PRUDP и жизненный цикл
/// соединения настоящего клиента на настоящем сервере.
/// </summary>
public class NexSessionLifecycleTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Syn_IsAnsweredWithSynAckOverTransport()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        using var client = await harness.ConnectClientAsync();

        await client.SendAsync(TestPackets.Syn());
        var synAck = await client.ReceivePacketAsync();

        Assert.Equal(PrudpPacketType.Syn, synAck.Type);
        Assert.Equal(PrudpFlags.Ack | PrudpFlags.HasSize, synAck.Flags);
        Assert.Equal(TestPackets.ServerType, synAck.SourceType);
        Assert.Equal(TestPackets.ServerPort, synAck.SourcePort);
        Assert.Equal(TestPackets.ClientType, synAck.DestType);
        Assert.Equal(TestPackets.ClientPort, synAck.DestPort);
        Assert.Equal(16, synAck.ConnectionSignature!.Length);
    }

    [Fact]
    public async Task Connect_CompletesHandshakeAndFiresHook()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        var connected = new TaskCompletionSource<NexConnection>(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.Server.OnConnect = connection => connected.TrySetResult(connection);
        using var client = await harness.ConnectClientAsync();

        var connectAck = await client.ConnectAsync("ticket"u8.ToArray());

        Assert.Equal(PrudpPacketType.Connect, connectAck.Type);
        Assert.Equal(PrudpFlags.Ack | PrudpFlags.HasSize, connectAck.Flags);
        Assert.Equal(1, connectAck.PacketId);
        Assert.Empty(connectAck.Payload);

        var connection = await connected.Task.WaitAsync(Wait);
        Assert.True(connection.IsConnected);
        Assert.Equal(1, harness.Server.ConnectionCount);
    }

    [Fact]
    public async Task Connect_WithWrongAccessKey_IsIgnoredAndLaterConnectSucceeds()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        var handler = new EchoHandler();
        harness.Server.RegisterHandler(TestMessages.TestProtocol, handler);
        using var client = await harness.ConnectClientAsync();
        await client.SendAsync(TestPackets.Syn());
        var synAck = await client.ReceivePacketAsync();

        // Неверный ключ не получает ответа, поэтому следующий пакет приходит только на верный.
        await client.SendAsync(
            TestPackets.Connect("wrong-key", synAck.ConnectionSignature, [], harness.Services.PacketSignatures));
        var connectAck = await client.ConnectAsync([]);

        Assert.Equal(PrudpPacketType.Connect, connectAck.Type);
        Assert.Equal(1, harness.Server.ConnectionCount);
    }

    [Fact]
    public async Task RepeatedPacketWithSameNumber_IsAcknowledgedButHandledOnce()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        var handler = new EchoHandler();
        harness.Server.RegisterHandler(TestMessages.TestProtocol, handler);
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);
        var request = TestMessages.Request(harness.Services.Settings, 42, 1);

        var first = await client.CallAsync(1, request);
        var repeated = await client.CallAsync(1, request);

        Assert.Equal(new ushort[] { 1 }, first.Acks);
        Assert.Single(first.Fragments);

        // Повтор подтверждён, но не обработан и не получил ответа.
        Assert.Equal(new ushort[] { 1 }, repeated.Acks);
        Assert.Empty(repeated.Fragments);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Disconnect_IsAcknowledgedAndTransportCloses()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        var disconnected = new TaskCompletionSource<NexConnection>(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.Server.OnDisconnect = connection => disconnected.TrySetResult(connection);
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);

        await client.SendAsync(TestPackets.Disconnect(9));
        var ack = await client.ReceivePacketAsync();

        Assert.Equal(PrudpPacketType.Disconnect, ack.Type);
        Assert.Equal(PrudpFlags.Ack, ack.Flags);
        Assert.Equal(9, ack.PacketId);

        var connection = await disconnected.Task.WaitAsync(Wait);
        Assert.Equal(NexCloseReason.ClientDisconnected, connection.CloseReason);
        Assert.Equal(0, harness.Server.ConnectionCount);

        // Транспорт закрывается: клиент получает кадр закрытия WebSocket.
        var (opcode, payload) = await client.Socket.ReceiveAsync(Wait);
        Assert.Equal(WebSocketFrame.CloseOpcode, opcode);
        Assert.Equal(new byte[] { 0x03, 0xE8 }, payload);
    }

    [Fact]
    public async Task IdleConnection_IsClosedByServer()
    {
        await using var harness = await IntegrationHarness.StartAsync(
            () => new NexServerOptions
            {
                FragmentPacing = TimeSpan.Zero,
                MaintenanceInterval = TimeSpan.FromMilliseconds(50),
                IdleTimeout = TimeSpan.FromMilliseconds(400),
                PingInterval = TimeSpan.Zero,
            });
        var disconnected = new TaskCompletionSource<NexConnection>(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.Server.OnDisconnect = connection => disconnected.TrySetResult(connection);
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);

        // Клиент молчит: сервер закрывает соединение, и клиент получает кадр закрытия.
        var (opcode, payload) = await client.Socket.ReceiveAsync(Wait);

        Assert.Equal(WebSocketFrame.CloseOpcode, opcode);
        var connection = await disconnected.Task.WaitAsync(Wait);
        Assert.Equal(NexCloseReason.IdleTimeout, connection.CloseReason);
        Assert.Equal(0, harness.Server.ConnectionCount);
    }

    [Fact]
    public async Task HandshakeNotCompleted_IsClosedByTimeout()
    {
        await using var harness = await IntegrationHarness.StartAsync(
            () => new NexServerOptions
            {
                FragmentPacing = TimeSpan.Zero,
                MaintenanceInterval = TimeSpan.FromMilliseconds(50),
                HandshakeTimeout = TimeSpan.FromMilliseconds(400),
            });
        var hooks = 0;
        harness.Server.OnConnect = _ => hooks++;
        harness.Server.OnDisconnect = _ => hooks++;

        // Соединение открыто, но SYN не отправляется.
        using var client = await harness.ConnectClientAsync();
        var (opcode, payload) = await client.Socket.ReceiveAsync(Wait);

        Assert.Equal(WebSocketFrame.CloseOpcode, opcode);
        await IntegrationHarness.WaitUntilAsync(() => harness.Server.ConnectionCount == 0);
        Assert.Equal(0, hooks);
    }

    [Fact]
    public async Task Kick_ClosesClientTransport()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        var connected = new TaskCompletionSource<NexConnection>(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.Server.OnConnect = connection => connected.TrySetResult(connection);
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);
        var connection = await connected.Task.WaitAsync(Wait);

        Assert.True(harness.Server.Kick(connection.Id));

        var (opcode, payload) = await client.Socket.ReceiveAsync(Wait);
        Assert.Equal(WebSocketFrame.CloseOpcode, opcode);
        await connection.Completion.WaitAsync(Wait);
        Assert.Equal(NexCloseReason.Kicked, connection.CloseReason);
        Assert.Equal(0, harness.Server.ConnectionCount);
    }
}
