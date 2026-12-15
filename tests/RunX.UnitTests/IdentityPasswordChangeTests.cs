using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Сценарий смены пароля: требуется текущий пароль, хеш заменяется, версия аккаунта
/// растёт, остальные сессии отзываются, всё проходит одной транзакцией.
/// </summary>
public class IdentityPasswordChangeTests
{
    [Fact]
    public async Task Change_ReplacesHashAndBumpsVersion()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var original = await context.Passwords.FindByAccountIdAsync(account.Id, CancellationToken.None);
        await context.SignInAsync("Player");
        context.Clock.Advance(TimeSpan.FromHours(1));
        context.UnitOfWork.Clear();

        var result = await context.Services.PasswordChange.ChangeAsync(
            account.Id, IdentityTestContext.Password, IdentityTestContext.OtherPassword, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var stored = context.Accounts.Accounts[0];
        Assert.Equal(2, stored.Version);
        Assert.Equal(context.Clock.UtcNow, stored.UpdatedAt);
        Assert.Equal(account.CreatedAt, stored.CreatedAt);

        var credential = await context.Passwords.FindByAccountIdAsync(account.Id, CancellationToken.None);
        Assert.NotEqual(original!.Hash, credential!.Hash);
        Assert.Equal(context.Clock.UtcNow, credential.ChangedAt);
        Assert.True(await context.Hasher.VerifyAsync(IdentityTestContext.OtherPassword, credential.Hash, CancellationToken.None));
        Assert.False(await context.Hasher.VerifyAsync(IdentityTestContext.Password, credential.Hash, CancellationToken.None));

        Assert.Equal(
            ["begin", "accounts.update", "passwords.save", "sessions.revokeAll", "commit"],
            context.UnitOfWork.Operations);
        var audit = Assert.Single(context.Audit.Events, e => e.Kind == IdentityAuditKind.PasswordChanged);
        Assert.Equal(account.Id, audit.AccountId);
    }

    [Fact]
    public async Task Change_RevokesOtherSessionsAndKeepsCurrent()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var current = await context.SignInAsync("Player");
        var other = await context.SignInAsync("Player");
        var currentSessionId = context.Sessions.Sessions[0].Id;
        Assert.NotEqual(current, other);
        context.UnitOfWork.Clear();

        var result = await context.Services.PasswordChange.ChangeAsync(
            account.Id, currentSessionId, IdentityTestContext.Password, IdentityTestContext.OtherPassword, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True((await context.Services.TokenValidator.ValidateAsync(current, CancellationToken.None)).IsSuccess);
        Assert.Equal(IdentityError.SessionRevoked, (await context.Services.TokenValidator.ValidateAsync(other, CancellationToken.None)).Error);
        Assert.Equal(
            ["begin", "accounts.update", "passwords.save", "sessions.revokeAllExcept", "commit"],
            context.UnitOfWork.Operations);
    }

    [Fact]
    public async Task Change_WithoutKeptSession_RevokesAllSessions()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var first = await context.SignInAsync("Player");
        var second = await context.SignInAsync("Player");

        await context.Services.PasswordChange.ChangeAsync(account.Id, IdentityTestContext.Password, IdentityTestContext.OtherPassword, CancellationToken.None);

        Assert.Equal(IdentityError.SessionRevoked, (await context.Services.TokenValidator.ValidateAsync(first, CancellationToken.None)).Error);
        Assert.Equal(IdentityError.SessionRevoked, (await context.Services.TokenValidator.ValidateAsync(second, CancellationToken.None)).Error);
    }

    [Fact]
    public async Task Change_NewPasswordWorksForSignIn()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");

        var change = await context.Services.PasswordChange.ChangeAsync(
            account.Id, IdentityTestContext.Password, IdentityTestContext.OtherPassword, CancellationToken.None);

        Assert.True(change.IsSuccess);
        Assert.Equal(IdentityError.InvalidCredentials, (await context.Services.SignIn.SignInAsync("Player", IdentityTestContext.Password, CancellationToken.None)).Error);
        Assert.True((await context.Services.SignIn.SignInAsync("Player", IdentityTestContext.OtherPassword, CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task Change_WrongCurrentPassword_PasswordMismatch()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var original = await context.Passwords.FindByAccountIdAsync(account.Id, CancellationToken.None);
        context.UnitOfWork.Clear();

        var result = await context.Services.PasswordChange.ChangeAsync(
            account.Id, IdentityTestContext.OtherPassword, IdentityTestContext.OtherPassword, CancellationToken.None);

        Assert.Equal(IdentityError.PasswordMismatch, result.Error);
        Assert.Equal(original, await context.Passwords.FindByAccountIdAsync(account.Id, CancellationToken.None));
        Assert.Equal(1, context.Accounts.Accounts[0].Version);
        Assert.DoesNotContain("begin", context.UnitOfWork.Operations);
        var audit = Assert.Single(context.Audit.Events, e => e.Kind == IdentityAuditKind.PasswordChangeFailed);
        Assert.Equal(IdentityError.PasswordMismatch, audit.Error);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("aaaaaaaaaaaa")]
    public async Task Change_WeakNewPassword_WeakPassword(string newPassword)
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");

        var result = await context.Services.PasswordChange.ChangeAsync(
            account.Id, IdentityTestContext.Password, newPassword, CancellationToken.None);

        Assert.Equal(IdentityError.WeakPassword, result.Error);
        Assert.Equal(1, context.Accounts.Accounts[0].Version);
    }

    [Fact]
    public async Task Change_NewPasswordEqualToNickname_WeakPassword()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("PlayerOne2026");

        var result = await context.Services.PasswordChange.ChangeAsync(
            account.Id, IdentityTestContext.Password, "playerone2026", CancellationToken.None);

        Assert.Equal(IdentityError.WeakPassword, result.Error);
    }

    [Fact]
    public async Task Change_DisabledAccount_AccountDisabled()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        await context.Services.AccountStatus.DisableAsync(account.Id, CancellationToken.None);

        var result = await context.Services.PasswordChange.ChangeAsync(
            account.Id, IdentityTestContext.Password, IdentityTestContext.OtherPassword, CancellationToken.None);

        Assert.Equal(IdentityError.AccountDisabled, result.Error);
    }

    [Fact]
    public async Task Change_DeletedAccount_AccountDeleted()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        await context.Services.AccountStatus.DeleteAsync(account.Id, CancellationToken.None);

        var result = await context.Services.PasswordChange.ChangeAsync(
            account.Id, IdentityTestContext.Password, IdentityTestContext.OtherPassword, CancellationToken.None);

        Assert.Equal(IdentityError.AccountDeleted, result.Error);
    }

    [Fact]
    public async Task Change_MissingAccount_AccountDeleted()
    {
        var context = IdentityTestContext.Create();

        var result = await context.Services.PasswordChange.ChangeAsync(
            new AccountId(999), IdentityTestContext.Password, IdentityTestContext.OtherPassword, CancellationToken.None);

        Assert.Equal(IdentityError.AccountDeleted, result.Error);
    }

    [Fact]
    public async Task Change_ConcurrentModification_ConcurrencyConflictAndNothingChanges()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var original = await context.Passwords.FindByAccountIdAsync(account.Id, CancellationToken.None);
        var token = await context.SignInAsync("Player");
        // Конкурент меняет аккаунт между чтением и записью.
        context.Accounts.BeforeUpdate = () => context.Accounts.BumpVersion(account.Id);
        context.UnitOfWork.Clear();

        var result = await context.Services.PasswordChange.ChangeAsync(
            account.Id, IdentityTestContext.Password, IdentityTestContext.OtherPassword, CancellationToken.None);

        Assert.Equal(IdentityError.ConcurrencyConflict, result.Error);
        Assert.Equal(original, await context.Passwords.FindByAccountIdAsync(account.Id, CancellationToken.None));
        Assert.Equal(2, context.Accounts.Accounts[0].Version);
        Assert.Equal("begin", context.UnitOfWork.Operations[0]);
        Assert.Equal("rollback", context.UnitOfWork.Operations[^1]);
        Assert.DoesNotContain("passwords.save", context.UnitOfWork.Operations);

        // Сессии не отозваны: транзакция откатана.
        Assert.True((await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None)).IsSuccess);
        var audit = Assert.Single(context.Audit.Events, e => e.Kind == IdentityAuditKind.PasswordChangeFailed);
        Assert.Equal(IdentityError.ConcurrencyConflict, audit.Error);
    }
}
