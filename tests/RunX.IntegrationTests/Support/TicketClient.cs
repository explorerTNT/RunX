using RunX.Protocol;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Имитация клиента с билетом на настоящем транспорте: вход на точке выдачи, сборка
/// нагрузки CONNECT и подключение к защищённой точке.
/// </summary>
internal static class TicketClient
{
    /// <summary>Контрольное число в нагрузке CONNECT.</summary>
    public const uint Check = 0x00C0FFEE;

    /// <summary>Ответ защищённой точки на нагрузку с контрольным числом: длина 4 и число плюс один.</summary>
    public static readonly byte[] CheckResponse = [4, 0, 0, 0, 0xEF, 0xFF, 0xC0, 0x00];

    /// <summary>Тишина, которая означает, что сервер не ответил на пакет.</summary>
    public static readonly TimeSpan QuietPeriod = TimeSpan.FromMilliseconds(600);

    /// <summary>Все три метода входа.</summary>
    public static readonly uint[] LoginMethods =
    [
        TicketGrantingHandler.LoginMethod, TicketGrantingHandler.LoginExMethod, TicketGrantingHandler.LoginWithContextMethod,
    ];

    /// <summary>Запускает точку выдачи, входит заданным методом и возвращает полученный билет.</summary>
    public static async Task<IssuedTicket> IssueAsync(IProtocolClock? clock = null) =>
        await LoginAsync(await TicketTestSupport.StartGrantingAsync(clock: clock), TicketGrantingHandler.LoginExMethod);

    /// <summary>Входит на точке выдачи заданным методом и расшифровывает полученный билет.</summary>
    public static async Task<IssuedTicket> LoginAsync(IntegrationHarness granting, uint method)
    {
        using var client = await granting.ConnectClientAsync();

        // На точке выдачи билета ещё нет: подключение проходит с пустой нагрузкой.
        var connectAck = await client.ConnectAsync([]);
        Assert.Empty(connectAck.Payload);

        var request = RmcMessage.CreateRequest(
            granting.Services.Settings, ProtocolIds.TicketGranting, method, 1, BuildBody(granting.Services, method));
        var result = await client.CallAsync(1, request);

        Assert.Null(result.ParseError);
        Assert.False(result.Response!.IsError);
        Assert.Equal(method, result.Response.Method);
        Assert.Equal(1u, result.Response.CallId);
        return method == TicketGrantingHandler.LoginWithContextMethod
            ? IssuedTicket.ReadWithContext(result.Response.Body, granting.Services)
            : IssuedTicket.ReadLogin(result.Response.Body, granting.Services);
    }

    /// <summary>
    /// Проводит SYN и отправляет CONNECT с заданной нагрузкой. Возвращает ответ сервера
    /// или null, если сервер промолчал.
    /// </summary>
    public static async Task<PrudpPacket?> TryConnectAsync(
        PrudpTestClient client,
        ProtocolServices services,
        byte[] payload)
    {
        await client.SendAsync(TestPackets.Syn());
        var synAck = await client.ReceivePacketAsync();
        Assert.Equal(PrudpPacketType.Syn, synAck.Type);

        await client.SendAsync(
            TestPackets.Connect(PrudpTestClient.AccessKey, synAck.ConnectionSignature, payload, services.PacketSignatures));
        try
        {
            return await client.ReceivePacketAsync(QuietPeriod);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>Подключается к защищённой точке с билетом и проверяет ответ на CONNECT.</summary>
    public static async Task<PrudpTestClient> ConnectSecureAsync(IntegrationHarness secure, IssuedTicket ticket)
    {
        var client = await secure.ConnectClientAsync();

        var connectAck = await TryConnectAsync(client, secure.Services, ticket.BuildConnectPayload(secure.Services, Check));

        Assert.NotNull(connectAck);
        Assert.Equal(PrudpPacketType.Connect, connectAck!.Type);
        Assert.Equal(PrudpFlags.Ack | PrudpFlags.HasSize, connectAck.Flags);
        Assert.Equal(CheckResponse, connectAck.Payload);
        return client;
    }

    /// <summary>
    /// Собирает тело запроса входа: имя пользователя и дополнительные данные, а для
    /// LoginWithContext ещё заголовок структуры и тип платформы.
    /// </summary>
    public static byte[] BuildBody(ProtocolServices services, uint method)
    {
        byte[] extraData = [0xEE, 0xDD, 0xCC];
        var writer = services.Streams.CreateWriter(services.Settings);
        if (method == TicketGrantingHandler.LoginWithContextMethod)
        {
            var content = services.Streams.CreateWriter(services.Settings);
            content.WriteU32(3);
            content.WriteString(TicketTestSupport.Username);
            content.Write(extraData);

            writer.WriteU8(1);
            writer.WriteU32((uint)content.Bytes.Length);
            writer.Write(content.Bytes.Span);
        }
        else
        {
            writer.WriteString(TicketTestSupport.Username);
            writer.Write(extraData);
        }

        return writer.ToArray();
    }
}
