using RunX.Protocol;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Сквозные на уровне ядра проверки пути билета без транспорта: точка выдачи выпускает билет,
/// клиент расшифровывает его ключом источника, защищённая точка проверяет его своим ключом.
/// Обе стороны собираются боевыми адаптерами фабрики.
/// </summary>
public class TicketFlowTests
{
    private const uint Check = 0x00C0FFEE;

    [Theory]
    [InlineData(0, KeyDerivationKind.New)]
    [InlineData(1, KeyDerivationKind.New)]
    [InlineData(0, KeyDerivationKind.Old)]
    [InlineData(1, KeyDerivationKind.Old)]
    public async Task IssuedTicket_PassesSecureEndpoint(int ticketVersion, KeyDerivationKind derivation)
    {
        var services = TestSupport.CreateServices(CreateSettings(ticketVersion, derivation));
        var clock = new ManualClock();
        var handler = new TicketGrantingHandler(
            services, TicketGrantingTestSupport.CreateOptions(new FakeLoginAuthorizer()), clock, new CapturingLog());
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();

        var login = await IssueAsync(services, handler, connection, TicketGrantingHandler.LoginMethod);
        var reply = LoginReply.ReadLogin(services.Streams.CreateReader(login.Body, services.Settings));

        Assert.Equal(ResultCodes.CoreSuccess, reply.Result);

        // Клиент расшифровывает билет ключом источника из ответа.
        Assert.True(ClientTicket.TryDecrypt(
            reply.Ticket, Convert.FromHexString(reply.SourceKey), services.Settings, services.Streams, services.Kerberos,
            out var clientTicket));

        // И собирает нагрузку CONNECT: внутренний блоб и проверочные данные под ключом сессии.
        var request = services.Streams.CreateWriter(services.Settings);
        request.WritePid(TicketTestData.UserPid);
        request.WriteU32(0x1234);
        request.WriteU32(Check);
        var payload = services.Streams.CreateWriter(services.Settings);
        payload.WriteBuffer(clientTicket!.Internal);
        payload.WriteBuffer(services.Kerberos.Encrypt(clientTicket.SessionKey, request.Bytes.Span));

        var validator = new KerberosTicketValidator(
            services.Settings, TicketTestData.SecureOptions(), services.Streams, services.Kerberos, clock);
        var result = await validator.ValidateAsync(payload.ToArray(), CancellationToken.None);

        Assert.True(result.IsAccepted);
        Assert.Equal(TicketTestData.UserPid, result.PrincipalId);
        Assert.Equal(
            new byte[] { 4, 0, 0, 0, 0xEF, 0xFF, 0xC0, 0x00 },
            result.Response.ToArray());
    }

    [Fact]
    public async Task EveryLogin_GetsItsOwnSessionKeyAndTicket()
    {
        var services = TestSupport.Services;
        var handler = new TicketGrantingHandler(
            services, TicketGrantingTestSupport.CreateOptions(new FakeLoginAuthorizer()), new ManualClock(), new CapturingLog());
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();

        var first = LoginReply.ReadLogin(
            TestSupport.CreateReader((await IssueAsync(services, handler, connection, TicketGrantingHandler.LoginMethod)).Body));
        var second = LoginReply.ReadLogin(
            TestSupport.CreateReader((await IssueAsync(services, handler, connection, TicketGrantingHandler.LoginExMethod)).Body));

        // Ключи сессии выдаёт стойкий генератор: два билета одного пользователя различаются.
        Assert.NotEqual(first.Ticket, second.Ticket);
        Assert.NotEqual(
            TicketGrantingTestSupport.UnwrapClientTicket(first).SessionKey,
            TicketGrantingTestSupport.UnwrapClientTicket(second).SessionKey);
    }

    [Fact]
    public async Task Ticket_ForOtherSecureAccount_IsRejectedByEndpoint()
    {
        var services = TestSupport.Services;
        var clock = new ManualClock();
        var handler = new TicketGrantingHandler(
            services,
            new TicketGrantingOptions
            {
                Secure = new SecureAccount(TicketTestData.SecurePid, TicketTestData.OtherSecurePassword),
                SecureStationUrl = TicketGrantingTestSupport.SecureStation,
                Authorizer = new FakeLoginAuthorizer(),
            },
            clock,
            new CapturingLog());
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();

        var reply = LoginReply.ReadLogin(
            TestSupport.CreateReader((await IssueAsync(services, handler, connection, TicketGrantingHandler.LoginMethod)).Body));
        Assert.True(ClientTicket.TryDecrypt(
            reply.Ticket, Convert.FromHexString(reply.SourceKey), services.Settings, services.Streams, services.Kerberos,
            out var clientTicket));

        var payload = services.Streams.CreateWriter(services.Settings);
        payload.WriteBuffer(clientTicket!.Internal);
        payload.WriteBuffer(services.Kerberos.Encrypt(clientTicket.SessionKey, new byte[16]));

        var validator = new KerberosTicketValidator(
            services.Settings, TicketTestData.SecureOptions(), services.Streams, services.Kerberos, clock);
        var result = await validator.ValidateAsync(payload.ToArray(), CancellationToken.None);

        // Билет выпущен для другой защищённой точки: другая точка его не читает.
        Assert.False(result.IsAccepted);
        Assert.Equal(ServerTicket.ChecksumFailure, result.Reason);
    }

    private static NexSettings CreateSettings(int ticketVersion, KeyDerivationKind derivation) => new()
    {
        NexVersion = 40000,
        StructHeader = true,
        PidSize = 8,
        AccessKey = TestSupport.AccessKey,
        KerberosKeySize = 32,
        KerberosKeyDerivation = derivation,
        KerberosTicketVersion = ticketVersion,
    };

    private static async Task<RmcMessage> IssueAsync(
        ProtocolServices services,
        TicketGrantingHandler handler,
        NexConnection connection,
        uint method)
    {
        var request = RmcMessage.CreateRequest(
            services.Settings, ProtocolIds.TicketGranting, method, 1, TicketGrantingTestSupport.BuildBody(method));
        var response = await handler.HandleAsync(connection, request, CancellationToken.None);
        Assert.NotNull(response);
        return response!;
    }
}
