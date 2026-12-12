using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки рукопожатия на защищённой точке с настоящей проверкой билета: билет из нагрузки
/// CONNECT восстанавливает личность пользователя, а без действующего билета соединение
/// не устанавливается.
/// </summary>
public class SecureConnectHandshakeTests
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    /// <summary>Момент выпуска билета, который к старту часов уже просрочен.</summary>
    private static readonly DateTimeOffset ExpiredAt = TicketTestData.IssuedAt - Lifetime - TimeSpan.FromSeconds(30);

    [Fact]
    public async Task ValidTicket_CompletesHandshakeAndNamesUser()
    {
        var clock = new ManualClock();
        await using var harness = CreateHarness(clock);
        var connects = 0;
        harness.Server.OnConnect = connection => connects++;
        var connection = await harness.OpenAsync();

        await harness.ConnectAsync(connection, TicketTestData.ValidPayload(TestSupport.Services));

        Assert.Equal(NexConnectionState.Connected, connection.State);
        Assert.Equal(TicketTestData.UserPid, connection.Pid);
        Assert.Equal(1, connects);

        // Ответ защищённой точки: длина 4 и контрольное число, увеличенное на единицу.
        var connectAck = harness.LastSent();
        Assert.Equal(PrudpPacketType.Connect, connectAck.Type);
        Assert.Equal(new byte[] { 4, 0, 0, 0, 1, 0, 0, 0 }, connectAck.Payload);

        // Неустановленное соединение не называет пользователя.
        Assert.DoesNotContain(harness.Log.Entries, entry => entry.Level == ProtocolLogLevel.Warning);
    }

    [Fact]
    public async Task Connect_WithoutTicket_IsRejected()
    {
        await using var harness = CreateHarness(new ManualClock());
        var connection = await harness.OpenAsync();

        await harness.ConnectAsync(connection);

        AssertHandshaking(harness, connection);
        Assert.Contains("CONNECT отклонён: билет отсутствует.", harness.Log.Text, StringComparison.Ordinal);
        Assert.Equal(0ul, connection.Pid);
    }

    [Fact]
    public async Task Connect_WithExpiredTicket_IsRejected()
    {
        await using var harness = CreateHarness(new ManualClock());

        // Билет выпущен раньше, чем закончился его срок действия, с запасом в полминуты.
        var expired = TicketTestData.IssueServerTicket(
            TestSupport.Services, timestamp: NexDateTime.FromUniversalTime(ExpiredAt));
        var payload = TicketTestData.ConnectPayload(TestSupport.Services, expired, TicketTestData.SessionKey, 0);
        var connection = await harness.OpenAsync();

        await harness.ConnectAsync(connection, payload);

        AssertHandshaking(harness, connection);
        Assert.Contains("CONNECT отклонён: срок действия билета истёк.", harness.Log.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Connect_WithTamperedTicket_IsRejected()
    {
        await using var harness = CreateHarness(new ManualClock());
        var payload = TicketTestData.ValidPayload(TestSupport.Services);
        payload[12] ^= 0xFF;
        var connection = await harness.OpenAsync();

        await harness.ConnectAsync(connection, payload);

        AssertHandshaking(harness, connection);
        Assert.Contains("CONNECT отклонён: контрольная сумма билета не совпала.", harness.Log.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Connect_WithTicketOfOtherSecureAccount_IsRejected()
    {
        await using var harness = CreateHarness(new ManualClock());
        var payload = TicketTestData.ConnectPayload(
            TestSupport.Services,
            TicketTestData.IssueServerTicket(TestSupport.Services, password: TicketTestData.OtherSecurePassword),
            TicketTestData.SessionKey,
            0);
        var connection = await harness.OpenAsync();

        await harness.ConnectAsync(connection, payload);

        AssertHandshaking(harness, connection);
        Assert.Contains("CONNECT отклонён: контрольная сумма билета не совпала.", harness.Log.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Connect_WithRequestForOtherUser_IsRejected()
    {
        await using var harness = CreateHarness(new ManualClock());
        var services = TestSupport.Services;
        var request = services.Streams.CreateWriter(services.Settings);
        request.WritePid(TicketTestData.UserPid + 1);
        request.WriteU32(1);
        request.WriteU32(0);
        var payload = services.Streams.CreateWriter(services.Settings);
        payload.WriteBuffer(TicketTestData.IssueServerTicket(services));
        payload.WriteBuffer(services.Kerberos.Encrypt(TicketTestData.SessionKey, request.Bytes.Span));
        var connection = await harness.OpenAsync();

        await harness.ConnectAsync(connection, payload.ToArray());

        AssertHandshaking(harness, connection);
        Assert.Contains("CONNECT отклонён: PID запроса не совпадает с PID билета.", harness.Log.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Connect_AfterRejectedTicket_ValidTicketStillConnects()
    {
        await using var harness = CreateHarness(new ManualClock());
        var connection = await harness.OpenAsync();
        await harness.ConnectAsync(connection);
        AssertHandshaking(harness, connection);

        // Клиент повторяет CONNECT уже с билетом: соединение устанавливается.
        await harness.ConnectAsync(connection, TicketTestData.ValidPayload(TestSupport.Services));

        Assert.Equal(NexConnectionState.Connected, connection.State);
        Assert.Equal(TicketTestData.UserPid, connection.Pid);
        Assert.Equal(PrudpPacketType.Connect, harness.LastSent().Type);
    }

    [Fact]
    public async Task Connect_WithWrongSignature_IsRejectedBeforeTicket()
    {
        await using var harness = CreateHarness(new ManualClock());
        var connection = await harness.OpenAsync();

        await harness.ConnectAsync(
            connection, TicketTestData.ValidPayload(TestSupport.Services), accessKey: TestSupport.OtherAccessKey);

        AssertHandshaking(harness, connection);
        Assert.Contains("CONNECT отклонён: подпись пакета не совпала.", harness.Log.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Log_NeverContainsTicketOrKeyBytes()
    {
        await using var harness = CreateHarness(new ManualClock());
        var valid = TicketTestData.ValidPayload(TestSupport.Services);
        var tampered = valid.ToArray();
        tampered[12] ^= 0xFF;
        var expired = TicketTestData.ConnectPayload(
            TestSupport.Services,
            TicketTestData.IssueServerTicket(
                TestSupport.Services, timestamp: NexDateTime.FromUniversalTime(ExpiredAt)),
            TicketTestData.SessionKey,
            0);
        var connection = await harness.OpenAsync();

        await harness.ConnectAsync(connection, tampered);
        await harness.ConnectAsync(connection, expired);
        await harness.ConnectAsync(connection, valid);

        var log = harness.Log.Text;
        Assert.Contains("срок действия билета истёк", log, StringComparison.Ordinal);
        Assert.DoesNotContain(Convert.ToHexString(TicketTestData.SessionKey), log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Convert.ToHexString(valid), log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Convert.ToHexString(valid[..16]), log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(TicketTestData.SecurePassword, log, StringComparison.Ordinal);
        Assert.DoesNotContain(TestSupport.AccessKey, log, StringComparison.Ordinal);
    }

    // Стенд защищённой точки с настоящей проверкой билета на заданных часах.
    private static ConnectionHarness CreateHarness(ManualClock clock) => new(
        ticketValidator: new KerberosTicketValidator(
            TestSupport.SwitchSettings,
            TicketTestData.SecureOptions(Lifetime),
            TestSupport.Services.Streams,
            TestSupport.Services.Kerberos,
            clock),
        clock: clock);

    private static void AssertHandshaking(ConnectionHarness harness, NexConnection connection)
    {
        Assert.Equal(NexConnectionState.Handshaking, connection.State);
        Assert.Equal(0ul, connection.Pid);

        // Отказ не получает ответа: клиент прислал только SYN и CONNECT.
        Assert.Single(harness.Sent);
        Assert.Equal(PrudpPacketType.Syn, harness.LastSent().Type);
    }
}
