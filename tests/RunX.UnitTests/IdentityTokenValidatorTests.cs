using System.Security.Cryptography;
using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Сценарий проверки токена: сессия действительна, пока не отозвана, не истекла и аккаунт активен.
/// Время последней активности обновляется не чаще заданного интервала.
/// </summary>
public class IdentityTokenValidatorTests
{
    // 42 и 43 символа «A»: 43 символа base64url кодируют 32 байта.
    private const string SecretA42 = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    private const string SecretA = SecretA42 + "A";

    [Fact]
    public async Task Validate_ValidToken_ReturnsSessionAndAccount()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var token = await context.SignInAsync("Player");

        var result = await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(account, result.Value.Account);
        Assert.Equal(SessionKind.User, result.Value.Session.Kind);
        Assert.Equal(context.Sessions.Sessions[0].Id, result.Value.Session.Id);
        Assert.True(result.Value.Session.IsValidAt(context.Clock.UtcNow));
        Assert.DoesNotContain(context.Audit.Events, e => e.Kind == IdentityAuditKind.TokenRejected);
    }

    [Fact]
    public async Task Validate_UnknownToken_SessionUnknown()
    {
        var context = IdentityTestContext.Create();
        var token = AccessToken.FromSecret(SessionKind.User, RandomNumberGenerator.GetBytes(AccessToken.SecretSize)).Value;

        var result = await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);

        Assert.Equal(IdentityError.SessionUnknown, result.Error);
        var audit = Assert.Single(context.Audit.Events);
        Assert.Equal(IdentityAuditKind.TokenRejected, audit.Kind);
        Assert.Null(audit.SessionId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-token")]
    [InlineData("u.")]
    [InlineData("u.AAAA")]
    [InlineData("x." + SecretA)]
    [InlineData("u-" + SecretA)]
    [InlineData("u." + SecretA + "A")]
    [InlineData("u." + SecretA42)]
    // Последний символ кодирования несёт лишние биты: запись неканоническая.
    [InlineData("u." + SecretA42 + "B")]
    [InlineData("u." + SecretA42 + "+")]
    [InlineData("u." + SecretA42 + "=")]
    public async Task Validate_MalformedToken_SessionUnknown(string? token)
    {
        var context = IdentityTestContext.Create();

        var result = await context.Services.TokenValidator.ValidateAsync(token!, CancellationToken.None);

        Assert.Equal(IdentityError.SessionUnknown, result.Error);
    }

    [Fact]
    public async Task Validate_RevokedSession_SessionRevoked()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var token = await context.SignInAsync("Player");
        var sessionId = context.Sessions.Sessions[0].Id;
        Assert.True((await context.Services.SessionRevocation.RevokeAsync(account.Id, sessionId, CancellationToken.None)).IsSuccess);
        context.Clock.Advance(TimeSpan.FromDays(40));

        // Отзыв проверяется раньше срока: даже после истечения срока причина отказа «отозвана».
        var result = await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);

        Assert.Equal(IdentityError.SessionRevoked, result.Error);
    }

    [Fact]
    public async Task Validate_ExpiredSession_SessionExpired()
    {
        var context = IdentityTestContext.Create();
        await context.RegisterAsync("Player");
        var token = await context.SignInAsync("Player");

        context.Clock.Advance(TimeSpan.FromDays(30) - TimeSpan.FromSeconds(1));
        Assert.True((await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None)).IsSuccess);

        context.Clock.Advance(TimeSpan.FromSeconds(1));
        var result = await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);

        Assert.Equal(IdentityError.SessionExpired, result.Error);
    }

    [Fact]
    public async Task Validate_DisabledAccount_AccountDisabled()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        await context.Services.AccountStatus.DisableAsync(account.Id, CancellationToken.None);
        // Сессия добавлена напрямую, минуя выдачу: проверка отклоняет её по состоянию аккаунта.
        var token = await AddSessionAsync(context, account.Id);

        var result = await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);

        Assert.Equal(IdentityError.AccountDisabled, result.Error);
    }

    [Fact]
    public async Task Validate_DeletedAccount_AccountDeleted()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        await context.Services.AccountStatus.DeleteAsync(account.Id, CancellationToken.None);
        var token = await AddSessionAsync(context, account.Id);

        var result = await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);

        Assert.Equal(IdentityError.AccountDeleted, result.Error);
    }

    [Fact]
    public async Task Validate_MissingAccount_AccountDeleted()
    {
        var context = IdentityTestContext.Create();
        var token = await AddSessionAsync(context, new AccountId(999));

        var result = await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);

        Assert.Equal(IdentityError.AccountDeleted, result.Error);
    }

    [Fact]
    public async Task Validate_UpdatesActivityNotSoonerThanInterval()
    {
        var context = IdentityTestContext.Create();
        await context.RegisterAsync("Player");
        var token = await context.SignInAsync("Player");

        // Через 4 минуты (интервал 5 минут) время активности не обновляется.
        context.Clock.Advance(TimeSpan.FromMinutes(4));
        var first = await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);
        Assert.Equal(ManualIdentityClock.Start, first.Value.Session.LastActivityAt);
        Assert.Equal(ManualIdentityClock.Start, context.Sessions.Sessions[0].LastActivityAt);
        Assert.DoesNotContain("sessions.updateActivity", context.UnitOfWork.Operations);

        // Через 5 минут от последней активности обновляется один раз.
        context.Clock.Advance(TimeSpan.FromMinutes(1));
        var second = await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);
        Assert.Equal(context.Clock.UtcNow, second.Value.Session.LastActivityAt);
        Assert.Equal(context.Clock.UtcNow, context.Sessions.Sessions[0].LastActivityAt);
        Assert.Single(context.UnitOfWork.Operations, operation => operation == "sessions.updateActivity");

        // Сразу после обновления снова не пишется.
        context.Clock.Advance(TimeSpan.FromSeconds(30));
        var third = await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);
        Assert.Equal(second.Value.Session.LastActivityAt, third.Value.Session.LastActivityAt);
        Assert.Single(context.UnitOfWork.Operations, operation => operation == "sessions.updateActivity");
    }

    [Fact]
    public async Task Validate_WithZeroInterval_UpdatesActivityOnEveryCheck()
    {
        var context = IdentityTestContext.Create(new IdentityOptions
        {
            PasswordIterations = IdentityOptions.MinPasswordIterations,
            ActivityUpdateInterval = TimeSpan.Zero,
        });
        await context.RegisterAsync("Player");
        var token = await context.SignInAsync("Player");

        context.Clock.Advance(TimeSpan.FromSeconds(1));
        await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);
        context.Clock.Advance(TimeSpan.FromSeconds(1));
        var result = await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);

        Assert.Equal(context.Clock.UtcNow, result.Value.Session.LastActivityAt);
        Assert.Equal(2, context.UnitOfWork.Operations.Count(operation => operation == "sessions.updateActivity"));
    }

    [Fact]
    public async Task Validate_DeviceSession_Accepted()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var token = await AddSessionAsync(context, account.Id, SessionKind.Device);

        var result = await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(SessionKind.Device, result.Value.Session.Kind);
    }

    [Fact]
    public async Task Validate_RejectionsAreAuditedWithoutToken()
    {
        var context = IdentityTestContext.Create();
        await context.RegisterAsync("Player");
        var token = await context.SignInAsync("Player");
        context.Clock.Advance(TimeSpan.FromDays(31));

        await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);

        var audit = Assert.Single(context.Audit.Events, e => e.Kind == IdentityAuditKind.TokenRejected);
        Assert.Equal(IdentityError.SessionExpired, audit.Error);
        Assert.Equal(context.Sessions.Sessions[0].Id, audit.SessionId);
        Assert.DoesNotContain(token, audit.ToString());
    }

    [Fact]
    public async Task Validate_NullToken_Throws()
    {
        var context = IdentityTestContext.Create();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => context.Services.TokenValidator.ValidateAsync((AccessToken)null!, CancellationToken.None));
    }

    // Добавляет сессию аккаунту напрямую в хранилище, минуя проверку состояния аккаунта при выдаче.
    private static async Task<string> AddSessionAsync(IdentityTestContext context, AccountId accountId, SessionKind kind = SessionKind.User)
    {
        var token = AccessToken.FromSecret(kind, RandomNumberGenerator.GetBytes(AccessToken.SecretSize));
        var hash = await context.Services.TokenHasher.HashAsync(token, CancellationToken.None);
        var now = context.Clock.UtcNow;
        var session = new Session((ulong)context.Sessions.Sessions.Count + 1000, accountId, kind, hash, now, now.AddDays(30), null, now);
        await context.Sessions.AddAsync(session, CancellationToken.None);
        return token.Value;
    }
}
