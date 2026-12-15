using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Сценарий смены состояния: отключение и удаление отзывают все сессии, удаление стирает
/// пароль и окончательно, версия аккаунта растёт, конкурентный конфликт даёт ошибку.
/// </summary>
public class IdentityAccountStatusTests
{
    [Fact]
    public async Task Disable_RevokesSessionsAndBumpsVersion()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var token = await context.SignInAsync("Player");
        context.Clock.Advance(TimeSpan.FromHours(1));
        context.UnitOfWork.Clear();

        var result = await context.Services.AccountStatus.DisableAsync(account.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var stored = context.Accounts.Accounts[0];
        Assert.Equal(AccountStatus.Disabled, stored.Status);
        Assert.Equal(2, stored.Version);
        Assert.Equal(context.Clock.UtcNow, stored.UpdatedAt);
        Assert.Equal(IdentityError.SessionRevoked, (await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None)).Error);
        Assert.Equal(context.Clock.UtcNow, context.Sessions.Sessions[0].RevokedAt);
        Assert.Equal(
            ["begin", "accounts.update", "sessions.revokeAll", "commit"],
            context.UnitOfWork.Operations);

        var audit = Assert.Single(context.Audit.Events, e => e.Kind == IdentityAuditKind.AccountStatusChanged);
        Assert.Equal(AccountStatus.Active, audit.PreviousStatus);
        Assert.Equal(AccountStatus.Disabled, audit.NewStatus);
        Assert.Null(audit.Error);
    }

    [Fact]
    public async Task Delete_RevokesSessionsAndErasesPassword()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var token = await context.SignInAsync("Player");
        context.UnitOfWork.Clear();

        var result = await context.Services.AccountStatus.DeleteAsync(account.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(AccountStatus.Deleted, context.Accounts.Accounts[0].Status);
        Assert.Equal(2, context.Accounts.Accounts[0].Version);
        Assert.Null(await context.Passwords.FindByAccountIdAsync(account.Id, CancellationToken.None));
        Assert.Equal(IdentityError.SessionRevoked, (await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None)).Error);
        Assert.Equal(
            ["begin", "accounts.update", "sessions.revokeAll", "passwords.delete", "commit"],
            context.UnitOfWork.Operations);
    }

    [Fact]
    public async Task Enable_ReactivatesDisabledAccount()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        await context.Services.AccountStatus.DisableAsync(account.Id, CancellationToken.None);
        Assert.Equal(IdentityError.AccountDisabled, (await context.Services.SignIn.SignInAsync("Player", IdentityTestContext.Password, CancellationToken.None)).Error);

        var result = await context.Services.AccountStatus.EnableAsync(account.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(AccountStatus.Active, context.Accounts.Accounts[0].Status);
        Assert.Equal(3, context.Accounts.Accounts[0].Version);
        var audit = context.Audit.Events.Last(e => e.Kind == IdentityAuditKind.AccountStatusChanged);
        Assert.Equal(AccountStatus.Disabled, audit.PreviousStatus);
        Assert.Equal(AccountStatus.Active, audit.NewStatus);

        // После включения вход снова работает, сессии прежние не восстанавливаются.
        Assert.True((await context.Services.SignIn.SignInAsync("Player", IdentityTestContext.Password, CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task Delete_IsTerminal()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        await context.Services.AccountStatus.DeleteAsync(account.Id, CancellationToken.None);

        var enable = await context.Services.AccountStatus.EnableAsync(account.Id, CancellationToken.None);
        var disable = await context.Services.AccountStatus.DisableAsync(account.Id, CancellationToken.None);

        Assert.Equal(IdentityError.AccountDeleted, enable.Error);
        Assert.Equal(IdentityError.AccountDeleted, disable.Error);
        Assert.Equal(AccountStatus.Deleted, context.Accounts.Accounts[0].Status);
        Assert.Equal(2, context.Accounts.Accounts[0].Version);
    }

    [Fact]
    public async Task Disable_Twice_IsIdempotent()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        await context.Services.AccountStatus.DisableAsync(account.Id, CancellationToken.None);

        var result = await context.Services.AccountStatus.DisableAsync(account.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, context.Accounts.Accounts[0].Version);
        Assert.Single(context.Audit.Events, e => e.Kind == IdentityAuditKind.AccountStatusChanged);
    }

    [Fact]
    public async Task Enable_ActiveAccount_IsIdempotent()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");

        var result = await context.Services.AccountStatus.EnableAsync(account.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, context.Accounts.Accounts[0].Version);
        Assert.DoesNotContain(context.Audit.Events, e => e.Kind == IdentityAuditKind.AccountStatusChanged);
    }

    [Fact]
    public async Task MissingAccount_AccountDeleted()
    {
        var context = IdentityTestContext.Create();

        var result = await context.Services.AccountStatus.DisableAsync(new AccountId(999), CancellationToken.None);

        Assert.Equal(IdentityError.AccountDeleted, result.Error);
        var audit = Assert.Single(context.Audit.Events, e => e.Kind == IdentityAuditKind.AccountStatusChanged);
        Assert.Equal(IdentityError.AccountDeleted, audit.Error);
        Assert.Null(audit.PreviousStatus);
    }

    [Fact]
    public async Task Disable_ConcurrentModification_ConcurrencyConflictAndSessionsStay()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var token = await context.SignInAsync("Player");
        context.Accounts.BeforeUpdate = () => context.Accounts.BumpVersion(account.Id);

        var result = await context.Services.AccountStatus.DisableAsync(account.Id, CancellationToken.None);

        Assert.Equal(IdentityError.ConcurrencyConflict, result.Error);
        Assert.Equal(AccountStatus.Active, context.Accounts.Accounts[0].Status);
        Assert.Equal("rollback", context.UnitOfWork.Operations[^1]);
        Assert.DoesNotContain("sessions.revokeAll", context.UnitOfWork.Operations);
        Assert.True((await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None)).IsSuccess);
        var audit = Assert.Single(context.Audit.Events, e => e.Kind == IdentityAuditKind.AccountStatusChanged);
        Assert.Equal(IdentityError.ConcurrencyConflict, audit.Error);
    }
}
