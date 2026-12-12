using RunX.Protocol;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки сборки точек фабрикой: защищённая точка получает настоящую проверку билета,
/// точка выдачи принимает подключение без билета и отвечает на вход, а настройки без ключа
/// доступа или со сроком действия, равным нулю, отвергаются.
/// </summary>
public class ProtocolModuleTicketTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task CreateSecureServer_AcceptsOnlyValidTicket()
    {
        var clock = new ManualClock();
        var log = new CapturingLog();
        var server = ProtocolModule.CreateSecureServer(
            TestSupport.Services, new NexServerOptions(), TicketTestData.SecureOptions(), log, clock);
        var transport = new FakeTransportConnection();
        await server.StartAsync(CancellationToken.None);
        var accept = server.AcceptAsync(transport, CancellationToken.None);

        // Подключение без билета отклоняется: соединение остаётся в рукопожатии.
        await ConnectAsync(transport, accept, []);
        Assert.Single(transport.Sent);
        Assert.DoesNotContain(server.Connections, connection => connection.IsConnected);

        // Подключение с билетом устанавливается и называет пользователя.
        await ConnectAsync(transport, accept, TicketTestData.ValidPayload(TestSupport.Services));

        var connection = Assert.Single(server.Connections);
        Assert.True(connection.IsConnected);
        Assert.Equal(TicketTestData.UserPid, connection.Pid);
        Assert.Contains("билет отсутствует", log.Text, StringComparison.Ordinal);

        await server.StopAsync(CancellationToken.None);
        await accept.WaitAsync(Wait);
    }

    [Fact]
    public async Task CreateTicketGrantingServer_AnswersLoginWithoutTicket()
    {
        var options = TicketGrantingTestSupport.CreateOptions(new FakeLoginAuthorizer());
        var server = ProtocolModule.CreateTicketGrantingServer(
            TestSupport.Services, new NexServerOptions { FragmentPacing = TimeSpan.Zero }, options, new CapturingLog(), new ManualClock());
        var transport = new FakeTransportConnection();
        await server.StartAsync(CancellationToken.None);
        var accept = server.AcceptAsync(transport, CancellationToken.None);

        // На точке выдачи билета ещё нет: подключение без него устанавливается.
        var connectAck = await ConnectAsync(transport, accept, []);
        Assert.Empty(connectAck.Payload);

        const uint method = TicketGrantingHandler.LoginExMethod;
        var request = RmcMessage.CreateRequest(
            TestSupport.SwitchSettings, ProtocolIds.TicketGranting, method, 5, TicketGrantingTestSupport.BuildBody(method));
        await transport.DeliverAsync(
            PrudpTestData.Encode(PrudpTestData.Data(1, TestSupport.Services.RmcEncoder.Encode(request))), accept);

        // Последний пакет сервера это данные ответа: подтверждение ушло перед ними.
        var response = PrudpTestData.DecodeSingle(transport.Sent[^1]);
        var parsed = TestSupport.Services.RmcDecoder.Parse(TestSupport.SwitchSettings, response.Payload);
        Assert.Null(parsed.Error);
        Assert.Equal(method, parsed.Message!.Method);
        Assert.Equal(5u, parsed.Message.CallId);
        var reply = LoginReply.ReadLogin(TestSupport.CreateReader(parsed.Message.Body));
        Assert.Equal(ResultCodes.CoreSuccess, reply.Result);
        Assert.Equal(TicketTestData.UserPid, reply.Pid);

        await server.StopAsync(CancellationToken.None);
        await accept.WaitAsync(Wait);
    }

    [Fact]
    public void CreateSecureServer_InvalidArguments_Throw()
    {
        var services = TestSupport.Services;
        var options = new NexServerOptions();
        var secure = TicketTestData.SecureOptions();
        var log = new NullProtocolLog();
        var clock = new ManualClock();

        Assert.Throws<ArgumentNullException>(() => ProtocolModule.CreateSecureServer(services, options, null!, log, clock));
        Assert.Throws<ArgumentNullException>(() => ProtocolModule.CreateSecureServer(null!, options, secure, log, clock));
        Assert.Throws<ArgumentNullException>(() => ProtocolModule.CreateSecureServer(services, null!, secure, log, clock));
        Assert.Throws<ArgumentNullException>(() => ProtocolModule.CreateSecureServer(services, options, secure, null!, clock));

        // Срок действия, равный нулю, делает проверку бессмысленной.
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ProtocolModule.CreateSecureServer(services, options, TicketTestData.SecureOptions(TimeSpan.Zero), log, clock));
    }

    [Fact]
    public void CreateTicketGrantingServer_InvalidArguments_Throw()
    {
        var services = TestSupport.Services;
        var options = new NexServerOptions();
        var granting = TicketGrantingTestSupport.CreateOptions(new FakeLoginAuthorizer());
        var log = new NullProtocolLog();

        Assert.Throws<ArgumentNullException>(
            () => ProtocolModule.CreateTicketGrantingServer(services, options, null!, log));
        Assert.Throws<ArgumentNullException>(
            () => ProtocolModule.CreateTicketGrantingServer(null!, options, granting, log));
        Assert.Throws<ArgumentNullException>(
            () => ProtocolModule.CreateTicketGrantingServer(services, null!, granting, log));
        Assert.Throws<ArgumentNullException>(
            () => ProtocolModule.CreateTicketGrantingServer(services, options, granting, null!));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CreateServer_EmptyAccessKey_Throws(bool secure)
    {
        // Значения по умолчанию у ключа доступа нет: пустой ключ отвергается при сборке.
        var services = TestSupport.CreateServices(new NexSettings { AccessKey = string.Empty, KerberosKeySize = 32 });
        var log = new NullProtocolLog();

        var error = Assert.Throws<ArgumentException>(
            () => secure
                ? ProtocolModule.CreateSecureServer(services, new NexServerOptions(), TicketTestData.SecureOptions(), log)
                : ProtocolModule.CreateTicketGrantingServer(
                    services, new NexServerOptions(), TicketGrantingTestSupport.CreateOptions(new FakeLoginAuthorizer()), log));

        Assert.Contains("Ключ доступа", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SecureAccount_EmptyPassword_Throws()
    {
        // Пароль защищённой точки тоже не имеет значения по умолчанию.
        Assert.Throws<ArgumentException>(() => new SecureAccount(1, string.Empty));
        Assert.Throws<ArgumentNullException>(() => new SecureAccount(1, null!));
    }

    [Fact]
    public void CreateSecureConnectionHandler_UsesGivenOptions()
    {
        var handler = ProtocolModule.CreateSecureConnectionHandler(
            TestSupport.Services,
            new SecureConnectionOptions { PublicStationType = 5, IncludePublicAddress = false });

        Assert.NotNull(handler);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ProtocolModule.CreateSecureConnectionHandler(
                TestSupport.Services,
                new SecureConnectionOptions { PublicStationType = 5, IncludePublicAddress = false, MaxStationUrls = 0 }));
    }

    // Проводит рукопожатие и возвращает ответ на CONNECT.
    private static async Task<PrudpPacket> ConnectAsync(FakeTransportConnection transport, Task accept, byte[] ticket)
    {
        await transport.DeliverAsync(PrudpTestData.Encode(PrudpTestData.Syn()), accept);
        var synAck = PrudpTestData.DecodeSingle(transport.Sent[^1]);
        await transport.DeliverAsync(
            PrudpTestData.Encode(PrudpTestData.Connect(TestSupport.AccessKey, synAck.ConnectionSignature, ticket)), accept);
        return PrudpTestData.DecodeSingle(transport.Sent[^1]);
    }
}
