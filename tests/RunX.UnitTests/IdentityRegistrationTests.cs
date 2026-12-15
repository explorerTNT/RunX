using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Сценарий регистрации: проверка ника и пароля, уникальность ника без учёта регистра,
/// запись аккаунта и учётных данных одной транзакцией, сессия не создаётся.
/// </summary>
public class IdentityRegistrationTests
{
    [Fact]
    public async Task Register_CreatesAccountAndCredentialInOneTransaction()
    {
        var context = IdentityTestContext.Create();

        var result = await context.Services.Registration.RegisterAsync("Player", IdentityTestContext.Password, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var account = result.Value;
        Assert.False(account.Id.IsNone);
        Assert.Equal("Player", account.Nickname.Display);
        Assert.Equal("player", account.Nickname.Normalized);
        Assert.Equal(AccountStatus.Active, account.Status);
        Assert.Equal(1, account.Version);
        Assert.Equal(ManualIdentityClock.Start, account.CreatedAt);
        Assert.Equal(ManualIdentityClock.Start, account.UpdatedAt);

        Assert.Single(context.Accounts.Accounts);
        Assert.Equal(account, context.Accounts.Accounts[0]);
        var credential = await context.Passwords.FindByAccountIdAsync(account.Id, CancellationToken.None);
        Assert.NotNull(credential);
        Assert.Equal(ManualIdentityClock.Start, credential.ChangedAt);
        Assert.True(await context.Hasher.VerifyAsync(IdentityTestContext.Password, credential.Hash, CancellationToken.None));

        // Аккаунт и учётные данные записаны между открытием и подтверждением одной транзакции.
        Assert.Equal(["begin", "accounts.add", "passwords.save", "commit"], context.UnitOfWork.Operations);
        Assert.False(context.UnitOfWork.IsOpen);

        // Сессия не создаётся: клиент входит отдельно.
        Assert.Empty(context.Sessions.Sessions);
        var audit = Assert.Single(context.Audit.Events);
        Assert.Equal(IdentityAuditKind.Registered, audit.Kind);
        Assert.Equal(account.Id, audit.AccountId);
        Assert.Equal("Player", audit.Nickname!.Value.Display);
    }

    [Fact]
    public async Task Register_TakenNickname_RejectedIgnoringCase()
    {
        var context = IdentityTestContext.Create();
        await context.RegisterAsync("Player");

        var result = await context.Services.Registration.RegisterAsync("PLAYER", IdentityTestContext.Password, CancellationToken.None);

        Assert.Equal(IdentityError.NicknameTaken, result.Error);
        Assert.Single(context.Accounts.Accounts);
        // Вторая регистрация не дошла до транзакции: в журнале только операции первой.
        Assert.Equal(["begin", "accounts.add", "passwords.save", "commit"], context.UnitOfWork.Operations);
    }

    [Fact]
    public async Task Register_InvalidNickname_RejectedBeforeHashing()
    {
        var context = IdentityTestContext.Create();

        var result = await context.Services.Registration.RegisterAsync("игрок", IdentityTestContext.Password, CancellationToken.None);

        Assert.Equal(IdentityError.InvalidNickname, result.Error);
        Assert.Equal(0, context.Hasher.HashCalls);
        Assert.Empty(context.Accounts.Accounts);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("aaaaaaaaaaaa")]
    public async Task Register_WeakPassword_RejectedBeforeHashing(string password)
    {
        var context = IdentityTestContext.Create();

        var result = await context.Services.Registration.RegisterAsync("Player", password, CancellationToken.None);

        Assert.Equal(IdentityError.WeakPassword, result.Error);
        Assert.Equal(0, context.Hasher.HashCalls);
    }

    [Fact]
    public async Task Register_PasswordEqualToNickname_IsWeak()
    {
        var context = IdentityTestContext.Create();

        var result = await context.Services.Registration.RegisterAsync("PlayerOne2026", "PlayerOne2026", CancellationToken.None);

        Assert.Equal(IdentityError.WeakPassword, result.Error);
    }

    [Fact]
    public async Task Register_StoreRejectsDuplicate_AccountNotSavedAndTransactionRolledBack()
    {
        var context = IdentityTestContext.Create();
        context.Accounts.RejectNextAdd = true;

        var result = await context.Services.Registration.RegisterAsync("Player", IdentityTestContext.Password, CancellationToken.None);

        // Гонка двух регистраций: хранилище отказало, транзакция откатана, аккаунта нет.
        Assert.Equal(IdentityError.NicknameTaken, result.Error);
        Assert.Empty(context.Accounts.Accounts);
        Assert.Equal(["begin", "accounts.add", "rollback"], context.UnitOfWork.Operations);
        Assert.Empty(context.Audit.Events);
    }

    [Fact]
    public async Task Register_StoreFailsOnCommit_ExceptionPropagatesAndTransactionRolledBack()
    {
        var context = IdentityTestContext.Create();
        context.UnitOfWork.FailOnCommit = true;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Services.Registration.RegisterAsync("Player", IdentityTestContext.Password, CancellationToken.None));

        Assert.Equal(["begin", "accounts.add", "passwords.save", "commit", "rollback"], context.UnitOfWork.Operations);
        Assert.False(context.UnitOfWork.IsOpen);
        Assert.Empty(context.Audit.Events);
    }

    [Fact]
    public async Task Register_AccountIdComesFromGenerator()
    {
        var secrets = new SequentialSecretGenerator();
        var context = IdentityTestContext.Create(secrets: secrets);

        var account = await context.RegisterAsync("Player");

        Assert.Equal(new AccountId(1), account.Id);
        Assert.Equal(2ul, secrets.NextNumber);
    }

    [Fact]
    public async Task Register_GeneratorCollision_SkipsTakenId()
    {
        var secrets = new SequentialSecretGenerator();
        var context = IdentityTestContext.Create(secrets: secrets);
        var taken = Account.Create(new AccountId(1), Nickname.Create("Taken"), ManualIdentityClock.Start);
        Assert.True(await context.Accounts.TryAddAsync(taken, CancellationToken.None));

        var account = await context.RegisterAsync("Player");

        Assert.Equal(new AccountId(2), account.Id);
    }

    [Fact]
    public async Task Register_NullPassword_Throws()
    {
        var context = IdentityTestContext.Create();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => context.Services.Registration.RegisterAsync("Player", null!, CancellationToken.None));
    }

    [Fact]
    public async Task Register_Cancelled_Throws()
    {
        var context = IdentityTestContext.Create();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => context.Services.Registration.RegisterAsync("Player", IdentityTestContext.Password, cancellation.Token));
        Assert.Empty(context.Accounts.Accounts);
    }
}
