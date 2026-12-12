using System.Collections.Concurrent;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки данных на соединении: подтверждения, диспетчеризация RMC и повторы пакетов.
/// </summary>
public class NexConnectionDataTests
{
    [Fact]
    public async Task Data_BeforeConnect_IsIgnored()
    {
        await using var harness = new ConnectionHarness();
        var handler = new RecordingHandler();
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, handler);
        await harness.OpenAsync();

        await harness.SendRmcAsync(1, RmcTestData.Request(1, 1));

        Assert.Empty(harness.Sent);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Data_AnswersWithAckThenResponse()
    {
        await using var harness = new ConnectionHarness();
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, new RecordingHandler());
        await harness.OpenConnectedAsync();

        await harness.SendRmcAsync(1, RmcTestData.Request(42, 1, 2));

        Assert.Equal(4, harness.Sent.Count);
        var ack = harness.Sent[2];
        Assert.Equal(PrudpPacketType.Data, ack.Type);
        Assert.Equal(PrudpFlags.Ack, ack.Flags);
        Assert.Equal(PrudpTestData.ServerType, ack.SourceType);
        Assert.Equal(PrudpTestData.ClientPort, ack.DestPort);
        Assert.Equal(1, ack.PacketId);

        var data = harness.Sent[3];
        Assert.Equal(PrudpPacketType.Data, data.Type);
        Assert.Equal(PrudpFlags.Reliable | PrudpFlags.NeedAck, data.Flags);
        Assert.Equal(0, data.FragmentId);
        Assert.Equal(1, data.PacketId);

        var response = harness.ReadRmc(data);
        Assert.Equal(RmcMode.Response, response.Mode);
        Assert.Equal(RmcTestData.TestProtocol, response.Protocol);
        Assert.Equal(RmcTestData.TestMethod, response.Method);
        Assert.Equal(42u, response.CallId);
        Assert.Equal(new byte[] { 1, 2 }, response.Body.ToArray());
    }

    [Fact]
    public async Task Data_RepeatedPacketWithSameNumber_IsAckedAgainButDispatchedOnce()
    {
        await using var harness = new ConnectionHarness();
        var handler = new RecordingHandler();
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, handler);
        await harness.OpenConnectedAsync();
        var request = RmcTestData.Request(42, 1);

        await harness.SendRmcAsync(1, request);
        await harness.SendRmcAsync(1, request);

        Assert.Equal(5, harness.Sent.Count);
        Assert.Equal(PrudpPacketType.Data, harness.Sent[^1].Type);
        Assert.Equal(PrudpFlags.Ack, harness.Sent[^1].Flags);
        Assert.Equal(1, harness.Sent[^1].PacketId);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Data_WithoutNeedAck_IsDispatchedWithoutAck()
    {
        await using var harness = new ConnectionHarness();
        var handler = new RecordingHandler();
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, handler);
        await harness.OpenConnectedAsync();
        var packet = PrudpTestData.Fragment(1, 0, RmcTestData.Encode(RmcTestData.Request(1, 1)));
        packet.Flags = PrudpFlags.None;

        await harness.SendAsync(packet);

        Assert.Single(handler.Requests);
        Assert.Equal(3, harness.Sent.Count);
        Assert.DoesNotContain(harness.Sent, sent => sent.Type == PrudpPacketType.Data && sent.HasFlag(PrudpFlags.Ack));
    }

    [Fact]
    public async Task Data_UnknownProtocol_AnswersNotImplemented()
    {
        await using var harness = new ConnectionHarness();
        await harness.OpenConnectedAsync();

        await harness.SendRmcAsync(1, RmcMessage.CreateRequest(TestSupport.SwitchSettings, 0x55, 3, 9, Array.Empty<byte>()));

        var response = harness.ReadRmc(harness.LastSent());
        Assert.Equal(RmcMode.Response, response.Mode);
        Assert.True(response.IsError);
        Assert.Equal(ResultCodes.CoreNotImplemented | NexResult.ErrorMask, response.Result);
        Assert.Equal(9u, response.CallId);
    }

    [Fact]
    public async Task Data_WhenHandlerThrows_AnswersErrorAndKeepsConnection()
    {
        await using var harness = new ConnectionHarness();
        harness.Server.RegisterHandler(
            RmcTestData.TestProtocol,
            new RecordingHandler((_, _, _) => throw new InvalidOperationException("сбой обработчика")));
        var connection = await harness.OpenConnectedAsync();

        await harness.SendRmcAsync(1, RmcTestData.Request(1, 1));

        var response = harness.ReadRmc(harness.LastSent());
        Assert.True(response.IsError);
        Assert.Equal(ResultCodes.CoreUnknown | NexResult.ErrorMask, response.Result);
        Assert.Equal(NexConnectionState.Connected, connection.State);

        harness.Server.RegisterHandler(RmcTestData.TestProtocol, new RecordingHandler());
        await harness.SendRmcAsync(2, RmcTestData.Request(2, 2));

        Assert.Equal(RmcMode.Response, harness.ReadRmc(harness.LastSent()).Mode);
    }

    [Fact]
    public async Task Data_WhenHandlerReturnsNull_SendsOnlyAck()
    {
        await using var harness = new ConnectionHarness();
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, new RecordingHandler((_, _, _) => default));
        await harness.OpenConnectedAsync();

        await harness.SendRmcAsync(1, RmcTestData.Request(1, 1));

        Assert.Equal(3, harness.Sent.Count);
        Assert.Equal(PrudpFlags.Ack, harness.LastSent().Flags);
    }

    [Fact]
    public async Task Data_OnRmcHookRunsBeforeHandler()
    {
        await using var harness = new ConnectionHarness();
        var order = new ConcurrentQueue<string>();
        harness.Server.OnRmc = (_, _) => order.Enqueue("хук");
        harness.Server.RegisterHandler(
            RmcTestData.TestProtocol,
            new RecordingHandler((_, request, _) =>
            {
                order.Enqueue("обработчик");
                return new ValueTask<RmcMessage?>(RmcTestData.Success((ushort)request.CallId));
            }));
        await harness.OpenConnectedAsync();

        await harness.SendRmcAsync(1, RmcTestData.Request(1, 1));

        Assert.Equal(new[] { "хук", "обработчик" }, order.ToArray());
    }

    [Fact]
    public async Task Data_WhenOnRmcHookThrows_RequestIsStillProcessed()
    {
        await using var harness = new ConnectionHarness();
        harness.Server.OnRmc = (_, _) => throw new InvalidOperationException("сбой хука");
        var handler = new RecordingHandler();
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, handler);
        await harness.OpenConnectedAsync();

        await harness.SendRmcAsync(1, RmcTestData.Request(1, 1));

        Assert.Single(handler.Requests);
        Assert.Equal(RmcMode.Response, harness.ReadRmc(harness.LastSent()).Mode);
    }

    [Fact]
    public async Task Data_MalformedRmc_IsDroppedWithWarning()
    {
        await using var harness = new ConnectionHarness();
        var handler = new RecordingHandler();
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, handler);
        await harness.OpenConnectedAsync();

        await harness.SendAsync(PrudpTestData.Data(1, [0xFF, 0xFF, 0xFF, 0xFF, 1]));

        Assert.Empty(handler.Requests);
        Assert.Equal(PrudpFlags.Ack, harness.LastSent().Flags);
        Assert.Contains(harness.Log.Entries, entry => entry.Level == ProtocolLogLevel.Warning);
    }

}
