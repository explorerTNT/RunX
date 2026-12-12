using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки обработчика точки выдачи билетов: три метода входа выдают один и тот же билет,
/// отказ входа и порченое тело оформлены кодами результата.
/// </summary>
public class TicketGrantingHandlerTests
{
    private const uint LoginWithContext = TicketGrantingHandler.LoginWithContextMethod;

    private const uint RequestTicket = 3;

    [Theory]
    [InlineData(TicketGrantingHandler.LoginMethod)]
    [InlineData(TicketGrantingHandler.LoginExMethod)]
    public async Task Login_AndLoginEx_IssueTicketForAllowedUser(uint method)
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        var random = new SequentialRandom(0x40);
        var authorizer = new FakeLoginAuthorizer();
        var handler = TicketGrantingTestSupport.CreateHandler(random, authorizer, harness.Log, harness.Clock);

        var response = await TicketGrantingTestSupport.InvokeAsync(
            connection, handler, method, TicketGrantingTestSupport.BuildBody(method));

        Assert.Equal(RmcMode.Response, response.Mode);
        Assert.False(response.IsError);
        Assert.Equal(method, response.Method);
        Assert.Equal(TicketGrantingTestSupport.CallId, response.CallId);

        var reply = LoginReply.ReadLogin(TestSupport.CreateReader(response.Body));
        Assert.Equal(ResultCodes.CoreSuccess, reply.Result);
        Assert.Equal(TicketTestData.UserPid, reply.Pid);
        Assert.Equal(TicketGrantingTestSupport.ServerName, reply.ServerName);
        Assert.Equal(TicketGrantingTestSupport.SecureStation.ToString(), reply.Station.ToString());
        Assert.Equal(new byte[] { 1, 2 }, reply.SpecialProtocols);
        Assert.Equal("prudp:/", reply.SpecialStation.ToString());
        Assert.Equal(NexDateTime.FromUniversalTime(TicketTestData.IssuedAt), reply.ServerTime);
        Assert.Equal(TicketGrantingTestSupport.SourceKeyHex, reply.SourceKey);

        AssertTicketIssued(random, authorizer, reply);
    }

    [Fact]
    public async Task LoginWithContext_IssuesTicketInFramedStructure()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        var random = new SequentialRandom(0x40);
        var authorizer = new FakeLoginAuthorizer();
        var handler = TicketGrantingTestSupport.CreateHandler(random, authorizer, harness.Log, harness.Clock);

        var response = await TicketGrantingTestSupport.InvokeAsync(
            connection, handler, LoginWithContext, TicketGrantingTestSupport.BuildBody(LoginWithContext));

        Assert.False(response.IsError);

        // Заголовок рамки: версия структуры и длина всего остального тела.
        var header = TestSupport.CreateReader(response.Body);
        Assert.Equal(LoginWithContextResponse.StructureVersion, header.ReadU8());
        Assert.Equal((uint)(response.Body.Length - 5), header.ReadU32());

        var reply = LoginReply.ReadWithContext(TestSupport.CreateReader(response.Body));
        Assert.Equal(LoginWithContextResponse.StructureVersion, reply.StructureVersion);
        Assert.Equal(TicketTestData.UserPid, reply.Pid);
        Assert.Equal(TicketGrantingTestSupport.SecureStation.ToString(), reply.Station.ToString());
        Assert.Equal(TicketGrantingTestSupport.ServerName, reply.ServerName);
        Assert.Equal(TicketGrantingTestSupport.SourceKeyHex, reply.SourceKey);
        Assert.Equal(NexDateTime.FromUniversalTime(TicketTestData.IssuedAt), reply.ServerTime);

        AssertTicketIssued(random, authorizer, reply);
    }

    [Theory]
    [InlineData(TicketGrantingHandler.LoginMethod)]
    [InlineData(TicketGrantingHandler.LoginExMethod)]
    public async Task Login_DeniedUser_ReportsErrorInResult(uint method)
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        var random = new SequentialRandom();
        var authorizer = new FakeLoginAuthorizer { Behavior = (_, _, _) => new(LoginAuthorization.Deny()) };
        var handler = TicketGrantingTestSupport.CreateHandler(random, authorizer, harness.Log, harness.Clock);

        var response = await TicketGrantingTestSupport.InvokeAsync(
            connection, handler, method, TicketGrantingTestSupport.BuildBody(method));

        // Отказ это не ошибка RMC, а код результата с битом ошибки в теле ответа.
        Assert.False(response.IsError);
        var reply = LoginReply.ReadLogin(TestSupport.CreateReader(response.Body));
        Assert.Equal(ResultCodes.AuthTokenParseError | NexResult.ErrorMask, reply.Result);
        Assert.Equal(0ul, reply.Pid);
        Assert.Empty(reply.Ticket);
        Assert.Equal(string.Empty, reply.SourceKey);
        Assert.Equal(TicketGrantingTestSupport.ServerName, reply.ServerName);

        // Ключи не выдавались вообще.
        Assert.Equal(0, random.Calls);
    }

    [Fact]
    public async Task LoginWithContext_DeniedUser_RespondsWithRmcError()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        var random = new SequentialRandom();
        var authorizer = new FakeLoginAuthorizer { Behavior = (_, _, _) => new(LoginAuthorization.Deny()) };
        var handler = TicketGrantingTestSupport.CreateHandler(random, authorizer, harness.Log, harness.Clock);

        var response = await TicketGrantingTestSupport.InvokeAsync(
            connection, handler, LoginWithContext, TicketGrantingTestSupport.BuildBody(LoginWithContext));

        Assert.True(response.IsError);
        Assert.Equal(ResultCodes.AuthTokenParseError | NexResult.ErrorMask, response.Result);
        Assert.Equal(TicketGrantingTestSupport.CallId, response.CallId);
        Assert.Equal(0, random.Calls);
    }

    [Theory]
    [InlineData(RequestTicket)]
    [InlineData(99u)]
    public async Task UnknownMethod_RespondsNotImplemented(uint method)
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        var authorizer = new FakeLoginAuthorizer();
        var handler = TicketGrantingTestSupport.CreateHandler(new SequentialRandom(), authorizer, harness.Log, harness.Clock);

        var response = await TicketGrantingTestSupport.InvokeAsync(connection, handler, method, ReadOnlyMemory<byte>.Empty);

        Assert.True(response.IsError);
        Assert.Equal(ResultCodes.CoreNotImplemented | NexResult.ErrorMask, response.Result);
        Assert.Equal(TicketGrantingTestSupport.CallId, response.CallId);
        Assert.Empty(authorizer.Requests);
    }

    [Theory]
    [InlineData(TicketGrantingHandler.LoginMethod, new byte[] { 0x05 })]
    [InlineData(TicketGrantingHandler.LoginExMethod, new byte[] { 0x03, 0x00, 0x61 })]
    [InlineData(LoginWithContext, new byte[] { 0x01 })]
    [InlineData(LoginWithContext, new byte[] { 0x01, 0x00, 0x00, 0x00, 0x08 })]
    public async Task BrokenBody_RespondsInvalidArgumentWithoutAuthorization(uint method, byte[] body)
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        var random = new SequentialRandom();
        var authorizer = new FakeLoginAuthorizer();
        var handler = TicketGrantingTestSupport.CreateHandler(random, authorizer, harness.Log, harness.Clock);

        var response = await TicketGrantingTestSupport.InvokeAsync(connection, handler, method, body);

        Assert.True(response.IsError);
        Assert.Equal(ResultCodes.CoreInvalidArgument | NexResult.ErrorMask, response.Result);
        Assert.Equal(TicketGrantingTestSupport.CallId, response.CallId);
        Assert.Empty(authorizer.Requests);
        Assert.Equal(0, random.Calls);
        Assert.Contains("не разобрано", harness.Log.Text, StringComparison.Ordinal);
    }

    // Проверяет выданный билет с обеих сторон: клиент расшифровывает его ключом источника,
    // защищённая точка читает внутренний блоб своим ключом, обе стороны сходятся на ключе сессии.
    private static void AssertTicketIssued(SequentialRandom random, FakeLoginAuthorizer authorizer, LoginReply reply)
    {
        var services = TestSupport.Services;

        // Ключ сессии выдан источником: 32 байта, затем 16 байта на ключ билета версии 1.
        Assert.Equal(
            new[] { TicketTestData.SessionKey.Length, ServerTicket.TicketKeySize },
            random.RequestedSizes);

        var clientTicket = TicketGrantingTestSupport.UnwrapClientTicket(reply);
        Assert.Equal(
            Enumerable.Range(0x40, TicketTestData.SessionKey.Length).Select(value => (byte)value).ToArray(),
            clientTicket.SessionKey);
        Assert.Equal(TicketTestData.SecurePid, clientTicket.Target);

        var serverTicket = ServerTicket.Decrypt(
            clientTicket.Internal, TicketTestData.SecureKey(), TestSupport.SwitchSettings, services.Streams,
            services.Kerberos, out var failure);
        Assert.Null(failure);
        Assert.Equal(TicketTestData.UserPid, serverTicket!.Source);
        Assert.Equal(clientTicket.SessionKey, serverTicket.SessionKey);
        Assert.Equal(NexDateTime.FromUniversalTime(TicketTestData.IssuedAt), serverTicket.Timestamp);

        // Разрешению переданы имя пользователя и дополнительные данные целиком.
        var request = Assert.Single(authorizer.Requests);
        Assert.Equal(TicketGrantingTestSupport.Username, request.Username);
        Assert.Equal(TicketGrantingTestSupport.ExtraData, request.ExtraData);
    }
}
