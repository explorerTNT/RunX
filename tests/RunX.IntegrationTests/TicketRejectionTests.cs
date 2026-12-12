using RunX.IntegrationTests.Support;
using RunX.Protocol.Domain;

namespace RunX.IntegrationTests;

/// <summary>
/// Сквозные отказы защищённой точки на настоящем транспорте: истёкший билет, испорченный
/// билет, чужой ключ и подключение без билета не устанавливают соединение, а причина отказа
/// попадает в журнал.
/// </summary>
public class TicketRejectionTests
{
    private const uint LoginWithContext = TicketGrantingHandler.LoginWithContextMethod;

    [Fact]
    public async Task ExpiredTicket_IsRejected()
    {
        var clock = new AdjustableClock();
        var ticket = await TicketClient.IssueAsync(clock);
        await using var secure = await TicketTestSupport.StartSecureAsync(clock: clock);
        using var client = await secure.ConnectClientAsync();

        // Срок действия билета истёк: сервер не отвечает на CONNECT.
        clock.AdvanceUtc(TicketTestSupport.Lifetime + TimeSpan.FromMinutes(1));
        Assert.Null(await ConnectAsync(client, secure, ticket));

        AssertRejected(secure, "срок действия билета истёк");
    }

    [Fact]
    public async Task ExpiredTicket_ThenFreshTicket_Connects()
    {
        var clock = new AdjustableClock();
        var expired = await TicketClient.IssueAsync(clock);
        await using var secure = await TicketTestSupport.StartSecureAsync(clock: clock);
        using var client = await secure.ConnectClientAsync();
        clock.AdvanceUtc(TicketTestSupport.Lifetime + TimeSpan.FromMinutes(1));
        Assert.Null(await ConnectAsync(client, secure, expired));

        // Билет, выпущенный после перевода часов, действителен на том же соединении.
        var fresh = await TicketClient.IssueAsync(clock);

        var connectAck = await ConnectAsync(client, secure, fresh);

        Assert.NotNull(connectAck);
        Assert.Equal(TicketClient.CheckResponse, connectAck!.Payload);
        Assert.Equal(TicketTestSupport.UserPid, Assert.Single(secure.Server.Connections).Pid);
    }

    [Fact]
    public async Task TamperedTicket_IsRejected()
    {
        var ticket = await TicketClient.IssueAsync();
        await using var secure = await TicketTestSupport.StartSecureAsync();
        using var client = await secure.ConnectClientAsync();
        var payload = ticket.BuildConnectPayload(secure.Services, TicketClient.Check);

        // Испорчен байт внутри билета сервера.
        payload[12] ^= 0xFF;

        Assert.Null(await TicketClient.TryConnectAsync(client, secure.Services, payload));

        AssertRejected(secure, "контрольная сумма билета не совпала");
    }

    [Theory]
    [InlineData(TicketGrantingHandler.LoginMethod)]
    [InlineData(LoginWithContext)]
    public async Task TamperedRequest_IsRejected(uint method)
    {
        await using var granting = await TicketTestSupport.StartGrantingAsync();
        var ticket = await TicketClient.LoginAsync(granting, method);
        await using var secure = await TicketTestSupport.StartSecureAsync();
        using var client = await secure.ConnectClientAsync();
        var payload = ticket.BuildConnectPayload(secure.Services, TicketClient.Check);

        // Испорчен последний байт запроса, зашифрованного ключом сессии.
        payload[^1] ^= 0x01;

        Assert.Null(await TicketClient.TryConnectAsync(client, secure.Services, payload));

        AssertRejected(secure, "запрос не расшифрован ключом сессии");
    }

    [Fact]
    public async Task TicketOfOtherSecureAccount_IsRejected()
    {
        // Билет выдан точкой выдачи, которая шифрует его для другой защищённой точки.
        await using var granting = await TicketTestSupport.StartGrantingAsync(securePassword: TicketTestSupport.OtherSecurePassword);
        var ticket = await TicketClient.LoginAsync(granting, TicketGrantingHandler.LoginMethod);
        await using var secure = await TicketTestSupport.StartSecureAsync();
        using var client = await secure.ConnectClientAsync();

        Assert.Null(await ConnectAsync(client, secure, ticket));

        AssertRejected(secure, "контрольная сумма билета не совпала");
    }

    [Fact]
    public async Task ConnectWithoutTicket_IsRejected()
    {
        await using var secure = await TicketTestSupport.StartSecureAsync();
        var connects = 0;
        secure.Server.OnConnect = _ => connects++;
        using var client = await secure.ConnectClientAsync();

        Assert.Null(await TicketClient.TryConnectAsync(client, secure.Services, []));

        AssertRejected(secure, "билет отсутствует");
        Assert.Equal(0, connects);
    }

    private static Task<PrudpPacket?> ConnectAsync(PrudpTestClient client, IntegrationHarness secure, IssuedTicket ticket) =>
        TicketClient.TryConnectAsync(client, secure.Services, ticket.BuildConnectPayload(secure.Services, TicketClient.Check));

    // Отказ не устанавливает соединение и не получает ответа, а причина названа в журнале.
    private static void AssertRejected(IntegrationHarness secure, string reason)
    {
        Assert.Contains($"CONNECT отклонён: {reason}.", secure.Log.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(secure.Server.Connections, connection => connection.IsConnected);
        Assert.DoesNotContain("рукопожатие завершено", secure.Log.Text, StringComparison.Ordinal);
    }
}
