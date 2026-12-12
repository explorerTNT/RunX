using RunX.IntegrationTests.Support;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests;

/// <summary>
/// Сквозной путь билета на настоящем транспорте: вход на точке выдачи, получение билета,
/// защищённое подключение с билетом, обмен сообщениями и отключение.
/// </summary>
public class TicketFlowTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData(TicketGrantingHandler.LoginMethod)]
    [InlineData(TicketGrantingHandler.LoginExMethod)]
    [InlineData(TicketGrantingHandler.LoginWithContextMethod)]
    public async Task Login_IssuesTicket_ThatOpensSecureConnection(uint method)
    {
        var authorizer = new FakeLoginAuthorizer();
        await using var granting = await TicketTestSupport.StartGrantingAsync(authorizer);
        var echo = new EchoHandler();
        var connected = new TaskCompletionSource<NexConnection>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var secure = await TicketTestSupport.StartSecureAsync(
            configureServer: server =>
            {
                server.RegisterHandler(TestMessages.TestProtocol, echo);
                server.OnConnect = connection => connected.TrySetResult(connection);
            });

        // Вход на точке выдачи: клиент получает билет и ключ, которым билет зашифрован.
        var ticket = await TicketClient.LoginAsync(granting, method);

        Assert.Equal(TicketTestSupport.UserPid, ticket.Pid);
        Assert.Equal(32, ticket.SessionKey.Length);
        Assert.Equal(TicketTestSupport.Username, Assert.Single(authorizer.Requests).Username);

        // Защищённое подключение с билетом: сервер называет пользователя из билета.
        using var client = await TicketClient.ConnectSecureAsync(secure, ticket);
        var connection = await connected.Task.WaitAsync(Wait);
        Assert.True(connection.IsConnected);
        Assert.Equal(TicketTestSupport.UserPid, connection.Pid);
        Assert.Equal(1, secure.Server.ConnectionCount);

        // Обмен сообщениями по установленному соединению.
        var result = await client.CallAsync(1, TestMessages.Request(secure.Services.Settings, 42, 1, 2, 3));

        Assert.Equal(new ushort[] { 1 }, result.Acks);
        Assert.Null(result.ParseError);
        Assert.Equal(RmcMode.Response, result.Response!.Mode);
        Assert.Equal(42u, result.Response.CallId);
        Assert.Equal(new byte[] { 1, 2, 3 }, result.Response.Body.ToArray());
        Assert.Equal(1, echo.Calls);

        // Отключение: подтверждение, закрытие соединения и кадр закрытия транспорта.
        var disconnected = new TaskCompletionSource<NexConnection>(TaskCreationOptions.RunContinuationsAsynchronously);
        secure.Server.OnDisconnect = connection => disconnected.TrySetResult(connection);
        await client.SendAsync(TestPackets.Disconnect(9));
        var ack = await client.ReceivePacketAsync();
        Assert.Equal(PrudpPacketType.Disconnect, ack.Type);
        Assert.Equal(9, ack.PacketId);
        Assert.Equal(NexCloseReason.ClientDisconnected, (await disconnected.Task.WaitAsync(Wait)).CloseReason);
        Assert.Equal(0, secure.Server.ConnectionCount);

        var (opcode, payload) = await client.Socket.ReceiveAsync(Wait);
        Assert.Equal(WebSocketFrame.CloseOpcode, opcode);

        // Журнал обеих точек не содержит секретов и данных запроса.
        var log = granting.Log.Text + Environment.NewLine + secure.Log.Text;
        Assert.DoesNotContain(TicketTestSupport.SecurePassword, log, StringComparison.Ordinal);
        Assert.DoesNotContain(PrudpTestClient.AccessKey, log, StringComparison.Ordinal);
        Assert.DoesNotContain(TicketTestSupport.Username, log, StringComparison.Ordinal);
        Assert.DoesNotContain(Convert.ToHexString(ticket.SessionKey), log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Convert.ToHexString(ticket.ServerBlob), log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Convert.ToHexString(TicketTestSupport.SourceKey), log, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EveryLogin_IssuesItsOwnSessionKey()
    {
        await using var granting = await TicketTestSupport.StartGrantingAsync();

        var first = await TicketClient.LoginAsync(granting, TicketGrantingHandler.LoginMethod);
        var second = await TicketClient.LoginAsync(granting, TicketGrantingHandler.LoginExMethod);

        // Ключи выдаёт стойкий генератор: два билета одного пользователя различаются.
        Assert.Equal(first.Pid, second.Pid);
        Assert.NotEqual(first.SessionKey, second.SessionKey);
        Assert.NotEqual(first.ServerBlob, second.ServerBlob);
    }

    [Fact]
    public async Task DeniedUser_GetsNoUsableTicket()
    {
        await using var granting = await TicketTestSupport.StartGrantingAsync(new FakeLoginAuthorizer { IsAllowed = _ => false });
        await using var secure = await TicketTestSupport.StartSecureAsync();
        using var grantingClient = await granting.ConnectClientAsync();
        await grantingClient.ConnectAsync([]);

        const uint method = TicketGrantingHandler.LoginExMethod;
        var result = await grantingClient.CallAsync(
            1,
            RmcMessage.CreateRequest(
                granting.Services.Settings, ProtocolIds.TicketGranting, method, 1, TicketClient.BuildBody(granting.Services, method)));

        // Отказ входа записан кодом результата, билета в ответе нет.
        var reader = granting.Services.Streams.CreateReader(result.Response!.Body, granting.Services.Settings);
        Assert.Equal(ResultCodes.AuthTokenParseError | NexResult.ErrorMask, reader.ReadU32());
        Assert.Equal(0ul, reader.ReadPid());
        Assert.Empty(reader.ReadBuffer().ToArray());

        // Без билета защищённая точка не устанавливает соединение.
        using var client = await secure.ConnectClientAsync();
        Assert.Null(await TicketClient.TryConnectAsync(client, secure.Services, []));
        Assert.Contains("CONNECT отклонён: билет отсутствует.", secure.Log.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(secure.Server.Connections, connection => connection.IsConnected);
    }
}
