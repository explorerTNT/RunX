using RunX.Identity;
using RunX.Identity.Adapters;
using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Фабрика конфигурации и адаптеры: ядро собирается с адаптерами по умолчанию,
/// адаптеры заменяются через порты, каталог аккаунтов отдаёт только активные аккаунты,
/// порт выдачи сессий работает поверх домена.
/// </summary>
public class IdentityModuleTests
{
    private static IdentityStores EmptyStores { get; } =
        new(new MemoryAccountRepository(), new MemoryPasswordRepository(), new MemorySessionRepository(), new MemoryUnitOfWork());

    [Fact]
    public void CreateServices_ReturnsAllServicesBehindInterfaces()
    {
        var options = new IdentityOptions { PasswordIterations = IdentityOptions.MinPasswordIterations };
        var clock = new ManualIdentityClock();
        var audit = new RecordingIdentityAudit();
        var secrets = new SequentialSecretGenerator();
        var hasher = new Pbkdf2PasswordHasher(options);
        var tokenHasher = new Sha256TokenHasher();

        var services = IdentityModule.CreateServices(EmptyStores, options, clock, audit, secrets, hasher, tokenHasher);

        Assert.Same(options, services.Options);
        Assert.Same(clock, services.Clock);
        Assert.Same(audit, services.Audit);
        Assert.Same(secrets, services.Secrets);
        Assert.Same(hasher, services.PasswordHasher);
        Assert.Same(tokenHasher, services.TokenHasher);
        Assert.NotNull(services.Registration);
        Assert.NotNull(services.SignIn);
        Assert.NotNull(services.TokenValidator);
        Assert.NotNull(services.SessionRevocation);
        Assert.NotNull(services.PasswordChange);
        Assert.NotNull(services.AccountStatus);
        Assert.IsType<AccountDirectory>(services.AccountDirectory);
        Assert.IsType<AccountSessionIssuer>(services.SessionIssuer);
        Assert.IsType<SessionDirectory>(services.SessionDirectory);
    }

    [Fact]
    public void CreateServices_UsesDefaultAdaptersWhenNotGiven()
    {
        var services = IdentityModule.CreateServices(EmptyStores, new IdentityOptions { PasswordIterations = IdentityOptions.MinPasswordIterations });

        Assert.IsType<SystemIdentityClock>(services.Clock);
        Assert.IsType<NullIdentityAudit>(services.Audit);
        Assert.IsType<RandomSecretGenerator>(services.Secrets);
        Assert.IsType<Pbkdf2PasswordHasher>(services.PasswordHasher);
        Assert.IsType<Sha256TokenHasher>(services.TokenHasher);
        Assert.Equal(new IdentityOptions().SessionLifetime, services.Options.SessionLifetime);
    }

    [Fact]
    public void CreateServices_DefaultOptionsAreSpecified()
    {
        var services = IdentityModule.CreateServices(EmptyStores);

        Assert.Equal(TimeSpan.FromDays(30), services.Options.SessionLifetime);
        Assert.Equal(600_000, services.Options.PasswordIterations);
        Assert.Equal(16, services.Options.PasswordSaltLength);
        Assert.Equal(32, services.Options.PasswordKeyLength);
    }

    [Fact]
    public void CreateServices_NullStores_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => IdentityModule.CreateServices(null!));
        Assert.Throws<ArgumentNullException>(
            () => IdentityModule.CreateServices(new IdentityStores(null!, new MemoryPasswordRepository(), new MemorySessionRepository(), new MemoryUnitOfWork())));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9_999)]
    [InlineData(10_000_001)]
    public void CreateServices_InvalidIterations_Throws(int iterations)
    {
        Assert.Throws<ArgumentException>(
            () => IdentityModule.CreateServices(EmptyStores, new IdentityOptions { PasswordIterations = iterations }));
    }

    [Fact]
    public void Constructor_NullService_Throws()
    {
        var services = IdentityTestContext.Create().Services;

        Assert.Throws<ArgumentNullException>(() => new IdentityServices(
            services.Options, services.Clock, services.Secrets, services.PasswordHasher, services.TokenHasher, services.Audit,
            services.Registration, services.SignIn, services.TokenValidator, services.SessionRevocation, services.PasswordChange,
            services.AccountStatus, null!, services.SessionIssuer, services.SessionDirectory));
        Assert.Throws<ArgumentNullException>(() => new IdentityServices(
            null!, services.Clock, services.Secrets, services.PasswordHasher, services.TokenHasher, services.Audit,
            services.Registration, services.SignIn, services.TokenValidator, services.SessionRevocation, services.PasswordChange,
            services.AccountStatus, services.AccountDirectory, services.SessionIssuer, services.SessionDirectory));
        Assert.Throws<ArgumentNullException>(() => new IdentityServices(
            services.Options, services.Clock, services.Secrets, services.PasswordHasher, services.TokenHasher, services.Audit,
            services.Registration, services.SignIn, services.TokenValidator, services.SessionRevocation, services.PasswordChange,
            services.AccountStatus, services.AccountDirectory, services.SessionIssuer, null!));
    }

    [Fact]
    public async Task AccountDirectory_ReturnsOnlyActiveAccounts()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player_One");
        var directory = context.Services.AccountDirectory;

        var entry = await directory.FindActiveAsync(account.Id, CancellationToken.None);
        Assert.NotNull(entry);
        Assert.Equal(account.Id, entry!.AccountId);
        Assert.Equal("Player_One", entry.Nickname);

        await context.Services.AccountStatus.DisableAsync(account.Id, CancellationToken.None);
        Assert.Null(await directory.FindActiveAsync(account.Id, CancellationToken.None));

        await context.Services.AccountStatus.EnableAsync(account.Id, CancellationToken.None);
        Assert.NotNull(await directory.FindActiveAsync(account.Id, CancellationToken.None));

        await context.Services.AccountStatus.DeleteAsync(account.Id, CancellationToken.None);
        Assert.Null(await directory.FindActiveAsync(account.Id, CancellationToken.None));
        Assert.Null(await directory.FindActiveAsync(new AccountId(999), CancellationToken.None));
    }

    [Fact]
    public async Task SessionIssuer_IssuesDeviceSessionForActiveAccount()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");

        var issued = await context.Services.SessionIssuer.IssueAsync(account.Id, SessionKind.Device, CancellationToken.None);

        Assert.Equal(SessionKind.Device, issued.Kind);
        Assert.Equal(account.Id, issued.AccountId);
        Assert.StartsWith("d.", issued.Token);
        Assert.Equal(ManualIdentityClock.Start.AddDays(30), issued.ExpiresAt);
        var stored = Assert.Single(context.Sessions.Sessions);
        Assert.Equal(issued.SessionId, stored.Id);
        Assert.NotEqual(issued.Token, stored.TokenHash);
        var validated = await context.Services.TokenValidator.ValidateAsync(issued.Token, CancellationToken.None);
        Assert.True(validated.IsSuccess);
        Assert.Equal(SessionKind.Device, validated.Value.Session.Kind);
    }

    [Fact]
    public async Task SessionIssuer_DisabledAccount_ThrowsIdentityException()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        await context.Services.AccountStatus.DisableAsync(account.Id, CancellationToken.None);

        var error = await Assert.ThrowsAsync<IdentityException>(
            () => context.Services.SessionIssuer.IssueAsync(account.Id, SessionKind.Device, CancellationToken.None).AsTask());

        Assert.Equal(IdentityError.AccountDisabled, error.Error);
        Assert.Empty(context.Sessions.Sessions);
    }

    [Fact]
    public async Task SessionIssuer_UnknownAccount_ThrowsIdentityException()
    {
        var context = IdentityTestContext.Create();

        var error = await Assert.ThrowsAsync<IdentityException>(
            () => context.Services.SessionIssuer.IssueAsync(new AccountId(999), SessionKind.User, CancellationToken.None).AsTask());

        Assert.Equal(IdentityError.AccountDeleted, error.Error);
    }

    [Fact]
    public async Task SessionIssuer_SessionIdComesFromGeneratorAndSkipsTaken()
    {
        var secrets = new SequentialSecretGenerator();
        var context = IdentityTestContext.Create(secrets: secrets);
        var account = await context.RegisterAsync("Player");
        await context.Services.SessionIssuer.IssueAsync(account.Id, SessionKind.Device, CancellationToken.None);
        var first = context.Sessions.Sessions[0].Id;
        var hash = await context.Services.TokenHasher.HashAsync(AccessToken.FromSecret(SessionKind.User, secrets.NextBytes(AccessToken.SecretSize)), CancellationToken.None);
        await context.Sessions.AddAsync(new Session(first + 1, account.Id, SessionKind.User, hash, ManualIdentityClock.Start, ManualIdentityClock.Start.AddDays(1), null, ManualIdentityClock.Start), CancellationToken.None);

        var issued = await context.Services.SessionIssuer.IssueAsync(account.Id, SessionKind.User, CancellationToken.None);

        Assert.Equal(first + 2, issued.SessionId);
    }

    [Fact]
    public void RandomSecretGenerator_ReturnsNonZeroDistinctValuesAndRequestedBytes()
    {
        var secrets = new RandomSecretGenerator();

        var values = new[] { secrets.NextUInt64(), secrets.NextUInt64(), secrets.NextUInt64() };
        Assert.All(values, value => Assert.NotEqual(0ul, value));
        Assert.Equal(3, values.Distinct().Count());
        Assert.Equal(32, secrets.NextBytes(32).Length);
        Assert.Empty(secrets.NextBytes(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => secrets.NextBytes(-1));
    }

    [Fact]
    public void SystemIdentityClock_UtcNowIsRecent()
    {
        var before = DateTimeOffset.UtcNow;

        var now = new SystemIdentityClock().UtcNow;

        Assert.InRange(now, before, DateTimeOffset.UtcNow);
        Assert.Equal(TimeSpan.Zero, now.Offset);
    }

    [Fact]
    public async Task NullIdentityAudit_SwallowsEvents()
    {
        IIdentityAudit audit = new NullIdentityAudit();

        await audit.WriteAsync(IdentityAuditEvent.SignInFailed(IdentityError.InvalidCredentials, ManualIdentityClock.Start), CancellationToken.None);
    }

    [Fact]
    public void Result_FailWithUndefinedError_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => IdentityResult.Fail((IdentityError)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => IdentityResult<string>.Fail((IdentityError)999));
    }

    [Fact]
    public void Result_ValueOfFailedResult_Throws()
    {
        var result = IdentityResult<string>.Fail(IdentityError.NicknameTaken);

        Assert.True(result.IsError);
        Assert.Equal(IdentityError.NicknameTaken, result.Error);
        Assert.Throws<InvalidOperationException>(() => result.Value);
        Assert.Throws<ArgumentNullException>(() => IdentityResult<string>.Ok(null!));
    }
}
