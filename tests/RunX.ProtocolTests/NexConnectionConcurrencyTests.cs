using System.Text;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки порядка обработки и параллелизма: пакеты одного соединения идут строго по порядку,
/// закрытие не мешает обработчику, а отправка в чужое соединение не приводит к взаимному ожиданию.
/// </summary>
public class NexConnectionConcurrencyTests
{
    [Fact]
    public async Task Packets_AreProcessedSequentiallyWhileHandlerBlocks()
    {
        await using var harness = new ConnectionHarness();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new RecordingHandler(async (_, request, _) =>
        {
            if (request.CallId == 1)
            {
                await release.Task;
            }

            return RmcTestData.Success((ushort)request.CallId);
        });
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, handler);
        await harness.OpenConnectedAsync();

        try
        {
            harness.Post(PrudpTestData.Data(1, RmcTestData.Encode(RmcTestData.Request(1))));
            harness.Post(PrudpTestData.Data(2, RmcTestData.Encode(RmcTestData.Request(2))));
            await ConnectionHarness.WaitUntilAsync(() => handler.Requests.Count == 1);

            // Второй запрос ждёт: первый обработчик ещё не закончил.
            await Task.Delay(50);
            Assert.Single(handler.Requests);

            release.TrySetResult();
            await ConnectionHarness.WaitUntilAsync(() => handler.Requests.Count == 2);
        }
        finally
        {
            release.TrySetResult();
        }

        Assert.Equal(new uint[] { 1, 2 }, handler.Requests.Select(request => request.CallId).ToArray());
    }

    [Fact]
    public async Task Close_DuringHandler_WaitsForHandlerToEnd()
    {
        await using var harness = new ConnectionHarness();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new RecordingHandler(async (_, request, _) =>
        {
            await release.Task;
            return RmcTestData.Success((ushort)request.CallId);
        });
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, handler);
        var disconnects = 0;
        harness.Server.OnDisconnect = _ => disconnects++;
        var connection = await harness.OpenConnectedAsync();

        try
        {
            harness.Post(PrudpTestData.Data(1, RmcTestData.Encode(RmcTestData.Request(1))));
            await ConnectionHarness.WaitUntilAsync(() => handler.Requests.Count == 1);

            // Хук закрытия не идёт параллельно с обработчиком.
            connection.RequestClose(NexCloseReason.Kicked);
            await Task.Delay(50);
            Assert.Equal(0, disconnects);

            release.TrySetResult();
            await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            release.TrySetResult();
        }

        Assert.Equal(1, disconnects);
        Assert.Equal(NexCloseReason.Kicked, connection.CloseReason);
    }

    [Fact]
    public async Task Handlers_PushingToEachOther_DoNotDeadlock()
    {
        await using var harness = new ConnectionHarness();
        var bothStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = 0;
        NexConnection first = null!, second = null!;
        var handler = new RecordingHandler(async (connection, request, token) =>
        {
            // Оба обработчика одновременно держат приём своего соединения.
            if (Interlocked.Increment(ref started) == 2)
            {
                bothStarted.TrySetResult();
            }

            await bothStarted.Task;
            var target = connection.Id == first.Id ? second : first;
            await target.SendNotificationAsync(new byte[] { 9 }, token);
            return RmcTestData.Success((ushort)request.CallId);
        });
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, handler);
        first = await harness.OpenAsync();
        second = await harness.OpenAsync();
        await harness.ConnectAsync(first);
        await harness.ConnectAsync(second);

        harness.PostTo(first, PrudpTestData.Data(1, RmcTestData.Encode(RmcTestData.Request(1))));
        harness.PostTo(second, PrudpTestData.Data(1, RmcTestData.Encode(RmcTestData.Request(2))));

        // SYN+ACK, CONNECT+ACK, подтверждение, уведомление и ответ: по пять пакетов на соединение.
        await harness.WaitForSentAsync(first, 5);
        await harness.WaitForSentAsync(second, 5);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Contains(harness.SentOf(first), packet => IsNotification(harness, packet));
        Assert.Contains(harness.SentOf(second), packet => IsNotification(harness, packet));
    }

    [Fact]
    public async Task Log_NeverContainsSecretsOrMessageBodies()
    {
        await using var harness = new ConnectionHarness();
        const string ticket = "TICKET-SECRET-123";
        const string ticketResponse = "RESPONSE-SECRET-777";
        const string body = "BODY-SECRET-456";
        harness.OnTicket(_ => new ValueTask<TicketValidationResult>(
            TicketValidationResult.Accept(Encoding.UTF8.GetBytes(ticketResponse))));
        var handler = new RecordingHandler((_, _, _) => throw new InvalidOperationException("EXCEPTION-SECRET"));
        harness.Server.RegisterHandler(RmcTestData.TestProtocol, handler);
        var connection = await harness.OpenAsync();
        await harness.SendAsync(PrudpTestData.Syn());
        var synAck = harness.LastSent();
        var badConnect = PrudpTestData.Connect(
            TestSupport.OtherAccessKey, synAck.ConnectionSignature, Encoding.UTF8.GetBytes(ticket));
        var goodConnect = PrudpTestData.Connect(
            TestSupport.AccessKey, synAck.ConnectionSignature, Encoding.UTF8.GetBytes(ticket));

        await harness.SendAsync(badConnect);
        await harness.SendAsync(goodConnect);
        await harness.SendRmcAsync(1, RmcTestData.Request(1, Encoding.UTF8.GetBytes(body)));
        await harness.SendAsync(PrudpTestData.Disconnect(1));
        await connection.Completion.WaitAsync(TimeSpan.FromSeconds(10));

        var log = harness.Log.Text;
        Assert.Contains("CONNECT отклонён", log, StringComparison.Ordinal);
        Assert.Contains("соединение закрыто", log, StringComparison.Ordinal);

        // Ключи доступа, билеты, подписи и тела сообщений в журнал не попадают.
        Assert.DoesNotContain(TestSupport.AccessKey, log, StringComparison.Ordinal);
        Assert.DoesNotContain(TestSupport.OtherAccessKey, log, StringComparison.Ordinal);
        Assert.DoesNotContain(ticket, log, StringComparison.Ordinal);
        Assert.DoesNotContain(ticketResponse, log, StringComparison.Ordinal);
        Assert.DoesNotContain(body, log, StringComparison.Ordinal);
        Assert.DoesNotContain("EXCEPTION-SECRET", log, StringComparison.Ordinal);
        Assert.DoesNotContain(Convert.ToHexString(synAck.ConnectionSignature!), log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Convert.ToHexString(goodConnect.Signature!), log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Convert.ToHexString(badConnect.Signature!), log, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNotification(ConnectionHarness harness, PrudpPacket packet) =>
        packet.Type == PrudpPacketType.Data
        && !packet.HasFlag(PrudpFlags.Ack)
        && harness.ReadRmc(packet).Protocol == ProtocolIds.Notifications;
}
