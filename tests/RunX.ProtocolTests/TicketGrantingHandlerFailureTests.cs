using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки сбоев обработчика точки выдачи билетов: исключения разрешения пользователя,
/// отмена, пустой ключ источника, состав журнала и аргументы конструктора.
/// </summary>
public class TicketGrantingHandlerFailureTests
{
    private const uint Login = TicketGrantingHandler.LoginMethod;

    private const uint LoginWithContext = TicketGrantingHandler.LoginWithContextMethod;

    [Theory]
    [InlineData(Login, false)]
    [InlineData(LoginWithContext, true)]
    public async Task AuthorizerThrows_ReportsAuthUnknownWithoutLeakingMessage(uint method, bool isErrorResponse)
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        var random = new SequentialRandom();
        var authorizer = new FakeLoginAuthorizer
        {
            Behavior = (_, _, _) => throw new InvalidOperationException("SECRET-EXCEPTION-MESSAGE"),
        };
        var handler = TicketGrantingTestSupport.CreateHandler(random, authorizer, harness.Log, harness.Clock);

        var response = await TicketGrantingTestSupport.InvokeAsync(
            connection, handler, method, TicketGrantingTestSupport.BuildBody(method));

        // Login с отказом отвечает телом с кодом результата, LoginWithContext ошибкой RMC.
        var code = isErrorResponse
            ? response.Result
            : LoginReply.ReadLogin(TestSupport.CreateReader(response.Body)).Result;
        Assert.Equal(ResultCodes.AuthUnknown | NexResult.ErrorMask, code);
        Assert.Equal(0, random.Calls);

        // В журнале только тип исключения, а не его сообщение.
        Assert.Contains("InvalidOperationException", harness.Log.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-EXCEPTION-MESSAGE", harness.Log.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AuthorizerCancelsWithoutRequest_ReportsAuthUnknown()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        var authorizer = new FakeLoginAuthorizer { Behavior = (_, _, _) => throw new OperationCanceledException() };
        var handler = TicketGrantingTestSupport.CreateHandler(new SequentialRandom(), authorizer, harness.Log, harness.Clock);

        var response = await TicketGrantingTestSupport.InvokeAsync(
            connection, handler, Login, TicketGrantingTestSupport.BuildBody(Login));

        Assert.Equal(
            ResultCodes.AuthUnknown | NexResult.ErrorMask,
            LoginReply.ReadLogin(TestSupport.CreateReader(response.Body)).Result);
    }

    [Fact]
    public async Task CancelledRequest_IsNotTurnedIntoResponse()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var authorizer = new FakeLoginAuthorizer
        {
            Behavior = (_, _, token) => ValueTask.FromCanceled<LoginAuthorization>(token),
        };
        var handler = TicketGrantingTestSupport.CreateHandler(new SequentialRandom(), authorizer, harness.Log, harness.Clock);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => TicketGrantingTestSupport.InvokeAsync(
                connection, handler, Login, TicketGrantingTestSupport.BuildBody(Login), cancellation.Token));
    }

    [Fact]
    public async Task EmptySourceKey_ReportsAuthUnknown()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        var authorizer = new FakeLoginAuthorizer(sourceKey: []);
        var handler = TicketGrantingTestSupport.CreateHandler(new SequentialRandom(), authorizer, harness.Log, harness.Clock);

        var response = await TicketGrantingTestSupport.InvokeAsync(
            connection, handler, Login, TicketGrantingTestSupport.BuildBody(Login));

        var reply = LoginReply.ReadLogin(TestSupport.CreateReader(response.Body));
        Assert.Equal(ResultCodes.AuthUnknown | NexResult.ErrorMask, reply.Result);
        Assert.Empty(reply.Ticket);
    }

    [Fact]
    public async Task Log_NeverContainsKeysTicketsOrRequestData()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        var authorizer = new FakeLoginAuthorizer();
        var handler = TicketGrantingTestSupport.CreateHandler(new SequentialRandom(), authorizer, harness.Log, harness.Clock);
        var replies = new List<LoginReply>();

        foreach (var method in new[] { Login, TicketGrantingHandler.LoginExMethod, LoginWithContext })
        {
            var response = await TicketGrantingTestSupport.InvokeAsync(
                connection, handler, method, TicketGrantingTestSupport.BuildBody(method));

            replies.Add(TicketGrantingTestSupport.ReadReply(method, response.Body));
        }

        var denying = TicketGrantingTestSupport.CreateHandler(
            new SequentialRandom(),
            new FakeLoginAuthorizer { Behavior = (_, _, _) => new(LoginAuthorization.Deny()) },
            harness.Log,
            harness.Clock);
        await TicketGrantingTestSupport.InvokeAsync(
            connection, denying, Login, TicketGrantingTestSupport.BuildBody(Login));

        var log = harness.Log.Text;
        Assert.Contains("билет выпущен", log, StringComparison.Ordinal);
        Assert.Contains("не разрешён", log, StringComparison.Ordinal);

        Assert.DoesNotContain(TicketGrantingTestSupport.Username, log, StringComparison.Ordinal);
        Assert.DoesNotContain(TicketTestData.SecurePassword, log, StringComparison.Ordinal);
        Assert.DoesNotContain(TestSupport.AccessKey, log, StringComparison.Ordinal);
        Assert.DoesNotContain(TicketGrantingTestSupport.SourceKeyHex, log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(
            Convert.ToHexString(TicketGrantingTestSupport.ExtraData), log, StringComparison.OrdinalIgnoreCase);

        foreach (var reply in replies)
        {
            Assert.DoesNotContain(reply.SourceKey, log, StringComparison.Ordinal);
            Assert.DoesNotContain(Convert.ToHexString(reply.Ticket), log, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Constructor_InvalidArguments_Throw()
    {
        var services = TestSupport.Services;
        var options = TicketGrantingTestSupport.CreateOptions(new FakeLoginAuthorizer());
        var clock = new ManualClock();
        var log = new CapturingLog();

        Assert.Throws<ArgumentNullException>(() => new TicketGrantingHandler(null!, options, clock, log));
        Assert.Throws<ArgumentNullException>(() => new TicketGrantingHandler(services, null!, clock, log));
        Assert.Throws<ArgumentNullException>(() => new TicketGrantingHandler(services, options, null!, log));
        Assert.Throws<ArgumentNullException>(() => new TicketGrantingHandler(services, options, clock, null!));

        // Обязательные значения могут остаться null только при явном нарушении контракта настроек.
        var empty = new TicketGrantingOptions { Secure = null!, SecureStationUrl = null!, Authorizer = null! };
        Assert.Throws<ArgumentNullException>(() => new TicketGrantingHandler(services, empty, clock, log));

        var noProtocols = new TicketGrantingOptions
        {
            Secure = TicketTestData.Account,
            SecureStationUrl = TicketGrantingTestSupport.SecureStation,
            SpecialProtocols = null!,
            Authorizer = new FakeLoginAuthorizer(),
        };
        Assert.Throws<ArgumentNullException>(() => new TicketGrantingHandler(services, noProtocols, clock, log));
    }
}
