using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Сценарий отзыва: одна сессия по идентификатору или все сессии аккаунта.
/// После отзыва токен перестаёт проходить проверку.
/// </summary>
public class IdentitySessionRevocationTests
{
    [Fact]
    public async Task Revoke_ById_StopsTokenValidation()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var token = await context.SignInAsync("Player");
        var sessionId = context.Sessions.Sessions[0].Id;

        var result = await context.Services.SessionRevocation.RevokeAsync(account.Id, sessionId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var stored = context.Sessions.Sessions[0];
        Assert.True(stored.IsRevoked);
        Assert.Equal(context.Clock.UtcNow, stored.RevokedAt);
        Assert.Equal(IdentityError.SessionRevoked, (await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None)).Error);

        var audit = Assert.Single(context.Audit.Events, e => e.Kind == IdentityAuditKind.SessionRevoked);
        Assert.Equal(account.Id, audit.AccountId);
        Assert.Equal(sessionId, audit.SessionId);
        Assert.Null(audit.Error);
    }

    [Fact]
    public async Task Revoke_UnknownSession_SessionUnknown()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");

        var result = await context.Services.SessionRevocation.RevokeAsync(account.Id, 424242, CancellationToken.None);

        Assert.Equal(IdentityError.SessionUnknown, result.Error);
        var audit = Assert.Single(context.Audit.Events, e => e.Kind == IdentityAuditKind.SessionRevoked);
        Assert.Equal(IdentityError.SessionUnknown, audit.Error);
    }

    [Fact]
    public async Task Revoke_OtherAccountsSession_SessionUnknown()
    {
        var context = IdentityTestContext.Create();
        var alice = await context.RegisterAsync("Alice");
        var bob = await context.RegisterAsync("Bob");
        var bobToken = await context.SignInAsync("Bob");
        var bobSession = context.Sessions.Sessions[0].Id;

        var result = await context.Services.SessionRevocation.RevokeAsync(alice.Id, bobSession, CancellationToken.None);

        // Чужая сессия неотличима от неизвестной и остаётся действующей.
        Assert.Equal(IdentityError.SessionUnknown, result.Error);
        Assert.False(context.Sessions.Sessions[0].IsRevoked);
        Assert.True((await context.Services.TokenValidator.ValidateAsync(bobToken, CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task Revoke_Twice_SessionRevoked()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        await context.SignInAsync("Player");
        var sessionId = context.Sessions.Sessions[0].Id;
        await context.Services.SessionRevocation.RevokeAsync(account.Id, sessionId, CancellationToken.None);

        var result = await context.Services.SessionRevocation.RevokeAsync(account.Id, sessionId, CancellationToken.None);

        Assert.Equal(IdentityError.SessionRevoked, result.Error);
    }

    [Fact]
    public async Task RevokeAll_RevokesEverySessionOfAccount()
    {
        var context = IdentityTestContext.Create();
        var alice = await context.RegisterAsync("Alice");
        var bob = await context.RegisterAsync("Bob");
        var aliceFirst = await context.SignInAsync("Alice");
        var aliceSecond = await context.SignInAsync("Alice");
        var bobToken = await context.SignInAsync("Bob");
        context.Clock.Advance(TimeSpan.FromHours(1));

        var result = await context.Services.SessionRevocation.RevokeAllAsync(alice.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(IdentityError.SessionRevoked, (await context.Services.TokenValidator.ValidateAsync(aliceFirst, CancellationToken.None)).Error);
        Assert.Equal(IdentityError.SessionRevoked, (await context.Services.TokenValidator.ValidateAsync(aliceSecond, CancellationToken.None)).Error);
        Assert.All(
            context.Sessions.Sessions.Where(session => session.AccountId == alice.Id),
            session => Assert.Equal(context.Clock.UtcNow, session.RevokedAt));

        // Сессии другого аккаунта не затронуты.
        Assert.True((await context.Services.TokenValidator.ValidateAsync(bobToken, CancellationToken.None)).IsSuccess);
        var audit = Assert.Single(context.Audit.Events, e => e.Kind == IdentityAuditKind.SessionsRevoked);
        Assert.Equal(alice.Id, audit.AccountId);
        Assert.Equal(2, audit.Count);
    }

    [Fact]
    public async Task RevokeAll_WithoutSessions_Succeeds()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");

        var result = await context.Services.SessionRevocation.RevokeAllAsync(account.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, Assert.Single(context.Audit.Events, e => e.Kind == IdentityAuditKind.SessionsRevoked).Count);
    }

    [Fact]
    public async Task Issuer_RevokeAllAsync_RevokesAccountSessions()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var token = await context.SignInAsync("Player");

        await context.Services.SessionIssuer.RevokeAllAsync(account.Id, CancellationToken.None);

        Assert.Equal(IdentityError.SessionRevoked, (await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None)).Error);
    }

    [Fact]
    public async Task Issuer_RevokeAsync_IgnoresForeignAndUnknownSessions()
    {
        var context = IdentityTestContext.Create();
        var alice = await context.RegisterAsync("Alice");
        var bob = await context.RegisterAsync("Bob");
        var bobToken = await context.SignInAsync("Bob");
        var bobSession = context.Sessions.Sessions[0].Id;

        // Порт не имеет канала ошибки: отказ отзыва не бросает исключения.
        await context.Services.SessionIssuer.RevokeAsync(alice.Id, bobSession, CancellationToken.None);
        await context.Services.SessionIssuer.RevokeAsync(alice.Id, 424242, CancellationToken.None);
        Assert.True((await context.Services.TokenValidator.ValidateAsync(bobToken, CancellationToken.None)).IsSuccess);

        // Своя сессия отзывается.
        await context.Services.SessionIssuer.RevokeAsync(bob.Id, bobSession, CancellationToken.None);
        Assert.Equal(IdentityError.SessionRevoked, (await context.Services.TokenValidator.ValidateAsync(bobToken, CancellationToken.None)).Error);
    }
}
