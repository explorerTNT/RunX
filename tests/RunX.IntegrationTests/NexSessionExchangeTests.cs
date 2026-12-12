using System.Text;
using RunX.IntegrationTests.Support;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests;

/// <summary>
/// Сквозной сценарий «транспорт плюс соединение»: обмен данными, фрагментация в обе стороны,
/// ретрансмиссия, PING и уведомления на настоящем сервере.
/// </summary>
public class NexSessionExchangeTests
{
    [Fact]
    public async Task Data_IsAcknowledgedAndAnswered()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        var handler = new EchoHandler();
        harness.Server.RegisterHandler(TestMessages.TestProtocol, handler);
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);

        var result = await client.CallAsync(1, TestMessages.Request(harness.Services.Settings, 42, 1, 2, 3));

        Assert.Equal(new ushort[] { 1 }, result.Acks);
        Assert.Null(result.ParseError);
        var response = result.Response!;
        Assert.Equal(RmcMode.Response, response.Mode);
        Assert.Equal(TestMessages.TestProtocol, response.Protocol);
        Assert.Equal(TestMessages.TestMethod, response.Method);
        Assert.Equal(42u, response.CallId);
        Assert.Equal(new byte[] { 1, 2, 3 }, response.Body.ToArray());
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task IncomingFragments_AreAssembledIntoRequest()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        var handler = new EchoHandler();
        harness.Server.RegisterHandler(TestMessages.TestProtocol, handler);
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);
        var encoded = harness.Services.RmcEncoder.Encode(
            TestMessages.Request(harness.Services.Settings, 42, 1, 2, 3, 4, 5));

        // Фрагменты идут одним буфером пакетов, как их может отправить клиент.
        await client.SendAsync(
            TestPackets.Fragment(1, 1, encoded[..2]),
            TestPackets.Fragment(2, 2, encoded[2..4]),
            TestPackets.Fragment(3, 0, encoded[4..]));

        var result = await client.ReadResponseAsync();

        Assert.Equal(new ushort[] { 1, 2, 3 }, result.Acks);
        Assert.Null(result.ParseError);
        Assert.Equal(42u, result.Response!.CallId);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, result.Response.Body.ToArray());
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Outgoing_LongResponse_ArrivesFragmented()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        harness.Server.RegisterHandler(TestMessages.TestProtocol, new EchoHandler(responseSize: 3000));
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);

        var result = await client.CallAsync(1, TestMessages.Request(harness.Services.Settings, 7));

        Assert.Null(result.ParseError);
        Assert.Equal(new byte[] { 1, 2, 0 }, result.Fragments.Select(fragment => fragment.FragmentId).ToArray());
        Assert.Equal(new ushort[] { 1, 2, 3 }, result.Fragments.Select(fragment => fragment.PacketId).ToArray());
        Assert.All(result.Fragments, fragment => Assert.Equal(PrudpFlags.Reliable | PrudpFlags.NeedAck, fragment.Flags));
        Assert.Equal(3000, result.Response!.Body.Length);
    }

    [Fact]
    public async Task UnacknowledgedResponse_IsRetransmittedUntilAcknowledged()
    {
        await using var harness = await IntegrationHarness.StartAsync(
            () => new NexServerOptions
            {
                FragmentPacing = TimeSpan.Zero,
                MaintenanceInterval = TimeSpan.FromMilliseconds(50),
                RetransmitInterval = TimeSpan.FromMilliseconds(200),
            });
        harness.Server.RegisterHandler(TestMessages.TestProtocol, new EchoHandler());
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);

        // Подтверждение на ответ не отправляется.
        var result = await client.CallAsync(1, TestMessages.Request(harness.Services.Settings, 7));
        var original = Assert.Single(result.Fragments);
        var repeated = await client.ReceivePacketAsync();

        Assert.Equal(original.PacketId, repeated.PacketId);
        Assert.Equal(original.Payload, repeated.Payload);

        await client.AckAsync(original.PacketId);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.ReceivePacketAsync(TimeSpan.FromMilliseconds(800)));
    }

    [Fact]
    public async Task ClientPing_IsAcknowledged()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);

        await client.SendAsync(TestPackets.Ping(0x0304));
        var ack = await client.ReceivePacketAsync();

        Assert.Equal(PrudpPacketType.Ping, ack.Type);
        Assert.Equal(PrudpFlags.Ack, ack.Flags);
        Assert.Equal(0x0304, ack.PacketId);
    }

    [Fact]
    public async Task ServerPing_ReachesClient()
    {
        await using var harness = await IntegrationHarness.StartAsync(
            () => new NexServerOptions
            {
                FragmentPacing = TimeSpan.Zero,
                MaintenanceInterval = TimeSpan.FromMilliseconds(50),
                PingInterval = TimeSpan.FromMilliseconds(200),
            });
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);

        var ping = await client.ReceivePacketAsync();

        Assert.Equal(PrudpPacketType.Ping, ping.Type);
        Assert.Equal(PrudpFlags.NeedAck, ping.Flags);

        // Клиент отвечает на серверный PING, и соединение продолжает работать.
        await client.SendAsync(TestPackets.Ping(ping.PacketId, PrudpFlags.Ack));
        await Task.Delay(300);
        Assert.Equal(1, harness.Server.ConnectionCount);
    }

    [Fact]
    public async Task Notification_ReachesClientAsNotificationRequest()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        var connected = new TaskCompletionSource<NexConnection>(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.Server.OnConnect = connection => connected.TrySetResult(connection);
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);
        var connection = await connected.Task.WaitAsync(TimeSpan.FromSeconds(10));

        await connection.SendNotificationAsync(new byte[] { 9, 9 }, CancellationToken.None);
        var packet = await client.ReceivePacketAsync();
        var notification = harness.Services.RmcDecoder.Parse(harness.Services.Settings, packet.Payload).Message!;

        Assert.Equal(PrudpFlags.Reliable | PrudpFlags.NeedAck, packet.Flags);
        Assert.Equal(RmcMode.Request, notification.Mode);
        Assert.Equal(ProtocolIds.Notifications, notification.Protocol);
        Assert.Equal(RmcMessage.NotificationMethod, notification.Method);
        Assert.Equal(RmcMessage.NotificationCallIdBase + 1, notification.CallId);
        Assert.Equal(new byte[] { 9, 9 }, notification.Body.ToArray());
    }

    [Fact]
    public async Task Log_NeverContainsAccessKeyOrMessageBodies()
    {
        const string ticket = "TICKET-SECRET-123";
        const string body = "BODY-SECRET-456";
        await using var harness = await IntegrationHarness.StartAsync();
        harness.Server.RegisterHandler(
            TestMessages.TestProtocol,
            new ThrowingHandler("EXCEPTION-SECRET"));
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync(Encoding.UTF8.GetBytes(ticket));

        await client.CallAsync(1, TestMessages.Request(harness.Services.Settings, 1, Encoding.UTF8.GetBytes(body)));
        await client.SendAsync(TestPackets.Disconnect(1));

        var log = harness.Log.Text;
        Assert.Contains("рукопожатие завершено", log, StringComparison.Ordinal);
        Assert.DoesNotContain(PrudpTestClient.AccessKey, log, StringComparison.Ordinal);
        Assert.DoesNotContain(ticket, log, StringComparison.Ordinal);
        Assert.DoesNotContain(body, log, StringComparison.Ordinal);
        Assert.DoesNotContain("EXCEPTION-SECRET", log, StringComparison.Ordinal);
    }
}
