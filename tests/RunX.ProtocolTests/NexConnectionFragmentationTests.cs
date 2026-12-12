using RunX.Protocol.Domain;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки фрагментации в обе стороны: сборка входящего сообщения, разрезание исходящего
/// и пауза между фрагментами.
/// </summary>
public class NexConnectionFragmentationTests
{
    [Fact]
    public async Task IncomingFragments_AreAssembledAndEachAcknowledged()
    {
        await using var harness = new ConnectionHarness();
        var handler = new RecordingHandler();
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, handler);
        await harness.OpenConnectedAsync();
        var encoded = RmcTestData.Encode(RmcTestData.Request(42, 1, 2, 3, 4, 5));

        await harness.SendAsync(
            PrudpTestData.Fragment(1, 1, encoded[..2]),
            PrudpTestData.Fragment(2, 2, encoded[2..4]),
            PrudpTestData.Fragment(3, 0, encoded[4..]));

        var request = Assert.Single(handler.Requests);
        Assert.Equal(42u, request.CallId);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, request.Body.ToArray());

        // SYN+ACK, CONNECT+ACK, три подтверждения и ответ.
        Assert.Equal(6, harness.Sent.Count);
        Assert.All(harness.Sent.Skip(2).Take(3), ack => Assert.Equal(PrudpFlags.Ack, ack.Flags));
        Assert.Equal(new ushort[] { 1, 2, 3 }, harness.Sent.Skip(2).Take(3).Select(ack => ack.PacketId).ToArray());
    }

    [Fact]
    public async Task Outgoing_LongResponse_IsFragmentedWithConsecutiveNumbers()
    {
        await using var harness = new ConnectionHarness();
        var body = PrudpTestData.Repeat(0x5A, 3000);
        harness.Server.RegisterHandler(
            RmcTestData.TestProtocol,
            new RecordingHandler((_, request, _) => new ValueTask<RmcMessage?>(RmcTestData.Success((ushort)request.CallId, body))));
        await harness.OpenConnectedAsync();

        await harness.SendRmcAsync(1, RmcTestData.Request(1, 1));

        var fragments = harness.Sent.Skip(3).ToArray();
        Assert.Equal(new byte[] { 1, 2, 0 }, fragments.Select(fragment => fragment.FragmentId).ToArray());
        Assert.Equal(new ushort[] { 1, 2, 3 }, fragments.Select(fragment => fragment.PacketId).ToArray());
        Assert.All(fragments, fragment => Assert.Equal(PrudpFlags.Reliable | PrudpFlags.NeedAck, fragment.Flags));

        var reassembled = fragments.SelectMany(fragment => fragment.Payload).ToArray();
        Assert.Equal(RmcTestData.Encode(RmcTestData.Success(1, body)), reassembled);
    }

    [Fact]
    public async Task Outgoing_LongResponse_WaitsPacingBetweenFragments()
    {
        // Ретрансмиссия отодвигается, чтобы продвижение времени не вызывало повторы.
        await using var harness = new ConnectionHarness(
            () => new NexServerOptions
            {
                FragmentPacing = TimeSpan.FromSeconds(5),
                RetransmitInterval = TimeSpan.FromHours(1),
            });
        var body = PrudpTestData.Repeat(0x5A, 3000);
        harness.Server.RegisterHandler(
            RmcTestData.TestProtocol,
            new RecordingHandler((_, request, _) => new ValueTask<RmcMessage?>(RmcTestData.Success((ushort)request.CallId, body))));
        var connection = await harness.OpenConnectedAsync();

        harness.Post(PrudpTestData.Data(1, RmcTestData.Encode(RmcTestData.Request(1, 1))));

        // Пока пауза не прошла, дальше первого фрагмента дело не идёт.
        await harness.WaitForSentAsync(4);
        Assert.Equal(1, harness.LastSent().FragmentId);
        Assert.Equal(4, harness.Sent.Count);

        await harness.AdvanceUntilSentAsync(connection, 5);
        await harness.AdvanceUntilSentAsync(connection, 6);

        Assert.Equal(new byte[] { 1, 2, 0 }, harness.Sent.TakeLast(3).Select(fragment => fragment.FragmentId).ToArray());
    }

    [Fact]
    public async Task IncomingMessage_OverLimit_ClosesConnection()
    {
        await using var harness = new ConnectionHarness(
            () => new NexServerOptions { FragmentPacing = TimeSpan.Zero, MaxIncomingMessageSize = 8 });
        var disconnects = 0;
        harness.Server.OnDisconnect = _ => disconnects++;
        var connection = await harness.OpenConnectedAsync();

        await harness.SendAsync(PrudpTestData.Fragment(1, 1, new byte[9]));
        await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(NexCloseReason.ProtocolViolation, connection.CloseReason);
        Assert.Equal(1, disconnects);
        Assert.Equal(1, harness.TransportOf(connection).CloseCount);
    }
}
