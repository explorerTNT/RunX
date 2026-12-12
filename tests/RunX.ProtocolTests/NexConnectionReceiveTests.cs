using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки устойчивости приёма: исключения хуков, неизвестные и порченые пакеты,
/// разрезанные пакеты и несколько пакетов в одном сообщении.
/// </summary>
public class NexConnectionReceiveTests
{
    [Fact]
    public async Task HookExceptions_DoNotBreakLifecycle()
    {
        await using var harness = new ConnectionHarness();
        harness.Server.OnConnect = _ => throw new InvalidOperationException("сбой хука");
        harness.Server.OnRmc = (_, _) => throw new InvalidOperationException("сбой хука");
        harness.Server.OnDisconnect = _ => throw new InvalidOperationException("сбой хука");
        var handler = new RecordingHandler();
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, handler);
        var connection = await harness.OpenConnectedAsync();

        await harness.SendRmcAsync(1, RmcTestData.Request(1, 1));
        Assert.Single(handler.Requests);
        Assert.Equal(NexConnectionState.Connected, connection.State);

        await harness.SendAsync(PrudpTestData.Disconnect(1));
        await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(NexCloseReason.ClientDisconnected, connection.CloseReason);
    }

    [Fact]
    public async Task UnknownPacketType_IsIgnored()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        var packet = PrudpTestData.Ping(1);
        packet.Type = (PrudpPacketType)8;

        await harness.SendAsync(packet);

        Assert.Equal(2, harness.Sent.Count);
        Assert.Equal(NexConnectionState.Connected, connection.State);
    }

    [Fact]
    public async Task GarbageBuffer_IsDroppedAndConnectionRecovers()
    {
        await using var harness = new ConnectionHarness();
        await harness.OpenAsync();

        // Мусор длиной не меньше заголовка пакета сразу отбрасывается как порча.
        await harness.SendRawAsync(new byte[12]);
        Assert.Empty(harness.Sent);

        await harness.SendAsync(PrudpTestData.Syn());

        Assert.Equal(PrudpPacketType.Syn, harness.LastSent().Type);
        Assert.Contains(harness.Log.Entries, entry => entry.Level == ProtocolLogLevel.Warning);
    }

    [Fact]
    public async Task PacketSplitAcrossMessages_IsJoined()
    {
        await using var harness = new ConnectionHarness();
        await harness.OpenAsync();
        var syn = PrudpTestData.Encode(PrudpTestData.Syn());

        await harness.SendRawAsync(syn[..5]);
        Assert.Empty(harness.Sent);

        await harness.SendRawAsync(syn[5..]);

        Assert.Equal(PrudpPacketType.Syn, Assert.Single(harness.Sent).Type);
    }

    [Fact]
    public async Task SeveralPacketsInOneMessage_AreProcessedInOrder()
    {
        await using var harness = new ConnectionHarness();
        await harness.OpenAsync();

        await harness.SendAsync(PrudpTestData.Ping(1), PrudpTestData.Ping(2));

        Assert.Equal(new ushort[] { 1, 2 }, harness.Sent.Select(packet => packet.PacketId).ToArray());
    }
}
