using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки надёжной доставки: подтверждения ACK и MULTI-ACK, ретрансмиссия с пределом
/// попыток и предел очереди отправки.
/// </summary>
public class NexConnectionReliabilityTests
{
    [Fact]
    public async Task Ack_StopsRetransmission()
    {
        await using var harness = new ConnectionHarness();
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, new RecordingHandler());
        await harness.OpenConnectedAsync();
        await harness.SendRmcAsync(1, RmcTestData.Request(1, 1));

        await harness.SendAsync(PrudpTestData.SingleAck(1));
        for (var tick = 0; tick < 4; tick++)
        {
            await harness.TickAsync();
        }

        // SYN+ACK, CONNECT+ACK, подтверждение запроса и ответ: повторов нет.
        Assert.Equal(4, harness.Sent.Count);
    }

    [Fact]
    public async Task MultiAck_StopsRetransmissionOfBaseAndExtras()
    {
        await using var harness = new ConnectionHarness();
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, new RecordingHandler());
        await harness.OpenConnectedAsync();
        await harness.SendRmcAsync(1, RmcTestData.Request(1, 1));
        await harness.SendRmcAsync(2, RmcTestData.Request(2, 2));

        await harness.SendAsync(PrudpTestData.MultiAckPacket(1, 2));
        for (var tick = 0; tick < 4; tick++)
        {
            await harness.TickAsync();
        }

        Assert.Equal(6, harness.Sent.Count);
    }

    [Fact]
    public async Task MultiAck_BaseOnly_LeavesLaterPacketPending()
    {
        await using var harness = new ConnectionHarness();
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, new RecordingHandler());
        await harness.OpenConnectedAsync();
        await harness.SendRmcAsync(1, RmcTestData.Request(1, 1));
        await harness.SendRmcAsync(2, RmcTestData.Request(2, 2));

        await harness.SendAsync(PrudpTestData.MultiAckPacket(1));
        await harness.TickAsync();
        await harness.TickAsync();

        Assert.Equal(7, harness.Sent.Count);
        Assert.Equal(2, harness.LastSent().PacketId);
    }

    [Fact]
    public async Task Retransmission_ResendsUnacknowledgedPacketAfterInterval()
    {
        await using var harness = new ConnectionHarness();
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, new RecordingHandler());
        var connection = await harness.OpenConnectedAsync();
        await harness.SendRmcAsync(1, RmcTestData.Request(1, 1));
        var original = harness.TransportOf(connection).Sent[^1];

        // Интервал ретрансмиссии 2 секунды: через секунду повтора ещё нет.
        await harness.TickAsync();
        Assert.Equal(4, harness.Sent.Count);

        await harness.TickAsync();
        Assert.Equal(5, harness.Sent.Count);
        Assert.Equal(original, harness.TransportOf(connection).Sent[^1]);

        await harness.SendAsync(PrudpTestData.SingleAck(1));
        for (var tick = 0; tick < 4; tick++)
        {
            await harness.TickAsync();
        }

        Assert.Equal(5, harness.Sent.Count);
    }

    [Fact]
    public async Task Retransmission_ClosesConnectionWhenAttemptsExhausted()
    {
        await using var harness = new ConnectionHarness(
            () => new NexServerOptions { MaxRetransmissions = 2, FragmentPacing = TimeSpan.Zero });
        var disconnects = 0;
        harness.Server.OnDisconnect = _ => disconnects++;
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, new RecordingHandler());
        var connection = await harness.OpenConnectedAsync();
        await harness.SendRmcAsync(1, RmcTestData.Request(1, 1));

        for (var tick = 0; tick < 10 && connection.State != NexConnectionState.Closed; tick++)
        {
            await harness.TickAsync();
        }

        await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(NexCloseReason.RetransmissionsExhausted, connection.CloseReason);
        Assert.Equal(1, disconnects);

        // Исходная отправка и две повторные.
        Assert.Equal(
            3,
            harness.Sent.Count(packet => packet.Type == PrudpPacketType.Data && packet.HasFlag(PrudpFlags.NeedAck)));
    }

    [Fact]
    public async Task SendWindow_ClosesConnectionWhenClientStopsAcknowledging()
    {
        await using var harness = new ConnectionHarness(
            () => new NexServerOptions { MaxPendingPackets = 1, FragmentPacing = TimeSpan.Zero });
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, new RecordingHandler());
        var connection = await harness.OpenConnectedAsync();

        await harness.SendRmcAsync(1, RmcTestData.Request(1, 1));
        await harness.SendRmcAsync(2, RmcTestData.Request(2, 2));

        await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(NexCloseReason.SendWindowExhausted, connection.CloseReason);
        Assert.Equal(1, harness.Sent.Count(packet => packet.Type == PrudpPacketType.Data && packet.HasFlag(PrudpFlags.Reliable)));

        // Второй запрос подтверждён, но ответ на него уже не отправлен.
        Assert.Equal(PrudpFlags.Ack, harness.LastSent().Flags);
        Assert.Equal(2, harness.LastSent().PacketId);
    }
}
