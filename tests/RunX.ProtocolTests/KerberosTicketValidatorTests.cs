using RunX.Protocol;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки билета на защищённой точке: действующий билет принимается и называет пользователя,
/// а пустой, испорченный, чужой, просроченный и несовпадающий билеты отклоняются
/// с названной причиной.
/// </summary>
public class KerberosTicketValidatorTests
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    [Fact]
    public async Task Validate_ValidTicket_AcceptsAndNamesUser()
    {
        var clock = new ManualClock();
        var validator = CreateValidator(clock);
        var payload = TicketTestData.ConnectPayload(
            TestSupport.Services, TicketTestData.IssueServerTicket(TestSupport.Services), TicketTestData.SessionKey, 0xCAFE);

        var result = await validator.ValidateAsync(payload, CancellationToken.None);

        Assert.True(result.IsAccepted);
        Assert.Equal(string.Empty, result.Reason);
        Assert.Equal(TicketTestData.UserPid, result.PrincipalId);

        // Ответ: длина 4 и контрольное число, увеличенное на единицу.
        var reader = TestSupport.CreateReader(result.Response);
        Assert.Equal(4u, reader.ReadU32());
        Assert.Equal(0xCAFFu, reader.ReadU32());
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public async Task Validate_CheckValueWrapsAround()
    {
        var payload = TicketTestData.ConnectPayload(
            TestSupport.Services, TicketTestData.IssueServerTicket(TestSupport.Services), TicketTestData.SessionKey, uint.MaxValue);

        var result = await CreateValidator(new ManualClock()).ValidateAsync(payload, CancellationToken.None);

        Assert.Equal(new byte[] { 4, 0, 0, 0, 0, 0, 0, 0 }, result.Response.ToArray());
    }

    [Fact]
    public async Task Validate_EmptyPayload_RejectsWithoutTicket()
    {
        var result = await CreateValidator(new ManualClock()).ValidateAsync(ReadOnlyMemory<byte>.Empty, CancellationToken.None);

        AssertRejected(result, "билет отсутствует");
    }

    [Fact]
    public async Task Validate_PayloadWithoutRequestBlob_RejectsAsNotParsed()
    {
        var payload = TicketTestData.ValidPayload(TestSupport.Services);

        var result = await CreateValidator(new ManualClock()).ValidateAsync(payload[..^1], CancellationToken.None);

        AssertRejected(result, "полезная нагрузка CONNECT не разобрана");
    }

    [Fact]
    public async Task Validate_TamperedTicket_RejectsWithChecksumFailure()
    {
        var payload = TicketTestData.ValidPayload(TestSupport.Services);
        payload[10] ^= 0xFF;

        var result = await CreateValidator(new ManualClock()).ValidateAsync(payload, CancellationToken.None);

        AssertRejected(result, ServerTicket.ChecksumFailure);
    }

    [Fact]
    public async Task Validate_TicketOfOtherSecureAccount_RejectsWithChecksumFailure()
    {
        var services = TestSupport.Services;
        var payload = TicketTestData.ConnectPayload(
            services,
            TicketTestData.IssueServerTicket(services, password: TicketTestData.OtherSecurePassword),
            TicketTestData.SessionKey,
            0);

        var result = await CreateValidator(new ManualClock()).ValidateAsync(payload, CancellationToken.None);

        AssertRejected(result, ServerTicket.ChecksumFailure);
    }

    [Fact]
    public async Task Validate_ExpiredTicket_RejectsAfterLifetime()
    {
        var clock = new ManualClock();
        var validator = CreateValidator(clock);
        var payload = TicketTestData.ValidPayload(TestSupport.Services);

        // Ровно на границе срока билет ещё действует, на секунду позже истекает.
        clock.Advance(Lifetime);
        Assert.True((await validator.ValidateAsync(payload, CancellationToken.None)).IsAccepted);

        clock.Advance(TimeSpan.FromSeconds(1));
        AssertRejected(await validator.ValidateAsync(payload, CancellationToken.None), "срок действия билета истёк");
    }

    [Fact]
    public async Task Validate_TamperedRequest_RejectsAsNotDecrypted()
    {
        var payload = TicketTestData.ValidPayload(TestSupport.Services);
        payload[^1] ^= 0x01;

        var result = await CreateValidator(new ManualClock()).ValidateAsync(payload, CancellationToken.None);

        AssertRejected(result, "запрос не расшифрован ключом сессии");
    }

    [Fact]
    public async Task Validate_RequestWithOtherSessionKey_RejectsAsNotDecrypted()
    {
        var services = TestSupport.Services;
        var request = services.Streams.CreateWriter(services.Settings);
        request.WritePid(TicketTestData.UserPid);
        request.WriteU32(1);
        request.WriteU32(0);
        var payload = services.Streams.CreateWriter(services.Settings);
        payload.WriteBuffer(TicketTestData.IssueServerTicket(services));
        payload.WriteBuffer(services.Kerberos.Encrypt(TicketTestData.SourceKey, request.Bytes.Span));

        var result = await CreateValidator(new ManualClock()).ValidateAsync(payload.ToArray(), CancellationToken.None);

        AssertRejected(result, "запрос не расшифрован ключом сессии");
    }

    [Fact]
    public async Task Validate_RequestOfWrongSize_Rejects()
    {
        var services = TestSupport.Services;
        var request = services.Streams.CreateWriter(services.Settings);
        request.WritePid(TicketTestData.UserPid);
        request.WriteU32(1);
        var payload = services.Streams.CreateWriter(services.Settings);
        payload.WriteBuffer(TicketTestData.IssueServerTicket(services));
        payload.WriteBuffer(services.Kerberos.Encrypt(TicketTestData.SessionKey, request.Bytes.Span));

        var result = await CreateValidator(new ManualClock()).ValidateAsync(payload.ToArray(), CancellationToken.None);

        AssertRejected(result, "размер запроса неверен");
    }

    [Fact]
    public async Task Validate_RequestNamesOtherUser_Rejects()
    {
        var services = TestSupport.Services;
        var request = services.Streams.CreateWriter(services.Settings);
        request.WritePid(TicketTestData.UserPid + 1);
        request.WriteU32(1);
        request.WriteU32(0);
        var payload = services.Streams.CreateWriter(services.Settings);
        payload.WriteBuffer(TicketTestData.IssueServerTicket(services));
        payload.WriteBuffer(services.Kerberos.Encrypt(TicketTestData.SessionKey, request.Bytes.Span));

        var result = await CreateValidator(new ManualClock()).ValidateAsync(payload.ToArray(), CancellationToken.None);

        AssertRejected(result, "PID запроса не совпадает с PID билета");
    }

    [Fact]
    public async Task Validate_TicketWithWrongSessionKeySize_Rejects()
    {
        var result = await CreateValidator(new ManualClock()).ValidateAsync(
            TicketTestData.ConnectPayload(
                TestSupport.Services,
                TicketTestData.ForgeServerBlob(TestSupport.Services, TicketTestData.SessionKey[..^1]),
                TicketTestData.SessionKey,
                0),
            CancellationToken.None);

        AssertRejected(result, ServerTicket.SessionKeyFailure);
    }

    [Fact]
    public async Task Validate_TicketWithBrokenTimestamp_Rejects()
    {
        var broken = NexDateTime.FromCalendar(2031, 15, 2, 3, 4, 5);
        var result = await CreateValidator(new ManualClock()).ValidateAsync(
            TicketTestData.ConnectPayload(
                TestSupport.Services,
                TicketTestData.IssueServerTicket(TestSupport.Services, timestamp: broken),
                TicketTestData.SessionKey,
                0),
            CancellationToken.None);

        AssertRejected(result, "метка времени билета неисправна");
    }

    [Fact]
    public async Task Reason_NeverContainsKeyOrTicketBytes()
    {
        var payload = TicketTestData.ValidPayload(TestSupport.Services);
        payload[^1] ^= 0x01;

        var result = await CreateValidator(new ManualClock()).ValidateAsync(payload, CancellationToken.None);

        Assert.DoesNotContain(Convert.ToHexString(TicketTestData.SessionKey), result.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(TicketTestData.SecurePassword, result.Reason, StringComparison.Ordinal);
        Assert.DoesNotContain(TicketTestData.UserPid.ToString(), result.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_InvalidArguments_Throw()
    {
        var services = TestSupport.Services;
        var options = TicketTestData.SecureOptions();
        var clock = new ManualClock();

        Assert.Throws<ArgumentNullException>(
            () => new KerberosTicketValidator(null!, options, services.Streams, services.Kerberos, clock));
        Assert.Throws<ArgumentNullException>(
            () => new KerberosTicketValidator(services.Settings, null!, services.Streams, services.Kerberos, clock));
        Assert.Throws<ArgumentNullException>(
            () => new KerberosTicketValidator(services.Settings, options, null!, services.Kerberos, clock));
        Assert.Throws<ArgumentNullException>(
            () => new KerberosTicketValidator(services.Settings, options, services.Streams, null!, clock));
        Assert.Throws<ArgumentNullException>(
            () => new KerberosTicketValidator(services.Settings, options, services.Streams, services.Kerberos, null!));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new KerberosTicketValidator(
                services.Settings, TicketTestData.SecureOptions(TimeSpan.Zero), services.Streams, services.Kerberos, clock));
    }

    private static KerberosTicketValidator CreateValidator(ManualClock clock) =>
        new(
            TestSupport.SwitchSettings,
            TicketTestData.SecureOptions(Lifetime),
            TestSupport.Services.Streams,
            TestSupport.Services.Kerberos,
            clock);

    private static void AssertRejected(TicketValidationResult result, string reason)
    {
        Assert.False(result.IsAccepted);
        Assert.True(result.Response.IsEmpty);
        Assert.Equal(0ul, result.PrincipalId);
        Assert.Equal(reason, result.Reason);
    }
}
