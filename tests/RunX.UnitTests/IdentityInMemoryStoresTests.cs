using RunX.Identity;
using RunX.Identity.Adapters.Memory;
using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Временные хранилища Identity в памяти: аккаунт и хеш пароля находят друг по другу,
/// ник уникален без учёта регистра, обновление проверяет версию, сессия находится по хешу
/// токена, отзыв и удаление истёкших работают, регистрация и вход проходят целиком.
/// </summary>
public sealed class IdentityInMemoryStoresTests
{
    [Fact]
    public async Task Accounts_KeepNicknameUniqueIgnoringCase()
    {
        var repository = new InMemoryAccountRepository();
        var first = Account.Create(new AccountId(1), Nickname.Create("Player"), ManualIdentityClock.Start);
        var second = Account.Create(new AccountId(2), Nickname.Create("PLAYER"), ManualIdentityClock.Start);

        Assert.True(await repository.TryAddAsync(first, CancellationToken.None));
        Assert.False(await repository.TryAddAsync(second, CancellationToken.None));
        Assert.Equal(first, await repository.FindByNicknameAsync("player", CancellationToken.None));
        Assert.Null(await repository.FindByIdAsync(new AccountId(2), CancellationToken.None));
    }

    [Fact]
    public async Task Accounts_UpdateChecksVersion()
    {
        var repository = new InMemoryAccountRepository();
        var account = Account.Create(new AccountId(1), Nickname.Create("Player"), ManualIdentityClock.Start);
        await repository.TryAddAsync(account, CancellationToken.None);
        var disabled = account.WithStatus(AccountStatus.Disabled, ManualIdentityClock.Start.AddMinutes(1));

        Assert.False(await repository.UpdateAsync(disabled, 2, CancellationToken.None));
        Assert.True(await repository.UpdateAsync(disabled, 1, CancellationToken.None));
        Assert.Equal(AccountStatus.Disabled, (await repository.FindByIdAsync(account.Id, CancellationToken.None))!.Status);
        Assert.Single(await repository.ListAsync(0, 10, CancellationToken.None));
    }

    [Fact]
    public async Task Sessions_AreFoundByTokenHashAndRevoked()
    {
        var clock = new ManualIdentityClock();
        var repository = new InMemorySessionRepository(TimeProvider.System);
        var session = new Session(1, new AccountId(1), SessionKind.User, "hash", clock.UtcNow, clock.UtcNow.AddDays(1), null, clock.UtcNow);
        await repository.AddAsync(session, CancellationToken.None);

        Assert.Equal(session, await repository.FindByTokenHashAsync("hash", CancellationToken.None));
        Assert.True(await repository.RevokeAsync(1, clock.UtcNow.AddMinutes(1), CancellationToken.None));
        Assert.False(await repository.RevokeAsync(1, clock.UtcNow.AddMinutes(2), CancellationToken.None));
        Assert.True((await repository.FindByIdAsync(1, CancellationToken.None))!.IsRevoked);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.AddAsync(new Session(2, new AccountId(1), SessionKind.User, "hash", clock.UtcNow, clock.UtcNow.AddDays(1), null, clock.UtcNow), CancellationToken.None));
    }

    [Fact]
    public async Task Sessions_ExpiredAreDeleted()
    {
        var clock = new ManualIdentityClock();
        var repository = new InMemorySessionRepository(TimeProvider.System);
        var now = clock.UtcNow;
        await repository.AddAsync(new Session(1, new AccountId(1), SessionKind.User, "a", now, now.AddHours(1), null, now), CancellationToken.None);
        await repository.AddAsync(new Session(2, new AccountId(1), SessionKind.User, "b", now, now.AddHours(2), null, now), CancellationToken.None);

        Assert.Equal(1, await repository.DeleteExpiredAsync(now.AddHours(1), CancellationToken.None));
        Assert.Null(await repository.FindByIdAsync(1, CancellationToken.None));
        Assert.NotNull(await repository.FindByIdAsync(2, CancellationToken.None));
        Assert.Equal(1, await repository.RevokeAllAsync(new AccountId(1), now, CancellationToken.None));
    }

    [Fact]
    public async Task Stores_SupportRegistrationAndSignIn()
    {
        var stores = InMemoryIdentityStores.Create();
        var services = IdentityModule.CreateServices(stores, IdentityTestContext.FastOptions);

        var registered = await services.Registration.RegisterAsync("Player", IdentityTestContext.Password, CancellationToken.None);
        var signedIn = await services.SignIn.SignInAsync("Player", IdentityTestContext.Password, CancellationToken.None);
        var duplicate = await services.Registration.RegisterAsync("player", IdentityTestContext.Password, CancellationToken.None);

        Assert.True(registered.IsSuccess);
        Assert.True(signedIn.IsSuccess);
        Assert.Equal(IdentityError.NicknameTaken, duplicate.Error);
        Assert.NotNull(await services.AccountDirectory.FindActiveAsync(registered.Value.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Accounts_AreSafeToUseFromSeveralThreads()
    {
        var repository = new InMemoryAccountRepository();
        var results = await Task.WhenAll(Enumerable.Range(1, 64).Select(async index =>
            await repository.TryAddAsync(Account.Create(new AccountId((ulong)index), Nickname.Create("User" + index), ManualIdentityClock.Start), CancellationToken.None)));

        Assert.All(results, added => Assert.True(added));
        Assert.Equal(64, (await repository.ListAsync(0, 100, CancellationToken.None)).Count());
    }

    [Fact]
    public void UnitOfWork_DoesNothing()
    {
        var unitOfWork = new InMemoryIdentityUnitOfWork();

        Assert.True(unitOfWork.BeginAsync(CancellationToken.None).IsCompletedSuccessfully);
        Assert.True(unitOfWork.CommitAsync(CancellationToken.None).IsCompletedSuccessfully);
        Assert.True(unitOfWork.RollbackAsync(CancellationToken.None).IsCompletedSuccessfully);
    }
}
