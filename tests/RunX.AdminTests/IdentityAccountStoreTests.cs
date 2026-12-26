using RunX.Admin.Adapters.Accounts;
using RunX.Admin.Domain;
using RunX.Admin.Ports;
using RunX.Identity.Adapters.Memory;
using RunX.Identity.Ports;
using AccountId = RunX.Identity.Domain.AccountId;
using AccountStatus = RunX.Identity.Domain.AccountStatus;
using IdentityAccount = RunX.Identity.Domain.Account;
using Nickname = RunX.Identity.Domain.Nickname;

namespace RunX.AdminTests;

/// <summary>
/// Адаптер аккаунтов над хранилищем Identity: показывает те же аккаунты, что и модуль, с тем же
/// идентификатором, ником, временем создания и состоянием; ищет по нику и началу идентификатора
/// RunX; запись отклоняется, потому что адаптер пока только читает.
/// </summary>
public sealed class IdentityAccountStoreTests
{
    private static readonly DateTimeOffset Start = new(2031, 2, 3, 4, 5, 6, TimeSpan.Zero);

    private static readonly ulong FoxId = 0x0123456789abcdefUL;

    [Fact]
    public async Task GetAndSearch_ReturnIdentityAccountsWithRunXIdentifiers()
    {
        var repository = await RepositoryWithThreeAccountsAsync();
        var store = new IdentityAccountStore(repository);

        var fox = await store.GetAsync(RunXAccountId.ToGuid(FoxId), CancellationToken.None);
        var byNickname = await store.SearchAsync(AccountQuery.Normalize("FOX", null, null), new PageRequest(), CancellationToken.None);
        var byHex = await store.SearchAsync(AccountQuery.Normalize("0123456789ab", null, null), new PageRequest(), CancellationToken.None);
        var byHexWithDashes = await store.SearchAsync(AccountQuery.Normalize("01234567-89ab", null, null), new PageRequest(), CancellationToken.None);

        Assert.NotNull(fox);
        Assert.Equal("Fox", fox.Nickname);
        Assert.Equal(AccountRole.User, fox.Role);
        Assert.Equal(AccountState.Active, fox.State);
        Assert.False(fox.IsBlocked);
        Assert.Equal(Start.AddDays(2), fox.CreatedAt);
        Assert.Single(byNickname.Items);
        Assert.Single(byHex.Items);
        Assert.Single(byHexWithDashes.Items);
    }

    [Fact]
    public async Task Get_ReturnsNullForUnknownAndForeignIdentifiers()
    {
        var store = new IdentityAccountStore(await RepositoryWithThreeAccountsAsync());

        Assert.Null(await store.GetAsync(RunXAccountId.ToGuid(999UL), CancellationToken.None));
        Assert.Null(await store.GetAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.Null(await store.GetAsync(Guid.Empty, CancellationToken.None));
    }

    [Fact]
    public async Task Search_FiltersBlockedAndPaginatesNewestFirst()
    {
        var repository = new InMemoryAccountRepository();
        await repository.TryAddAsync(Create(1, "OldOne", Start), CancellationToken.None);
        await repository.TryAddAsync(Create(2, "Middle", Start.AddDays(1)), CancellationToken.None);
        var blocked = Create(3, "NewOne", Start.AddDays(2));
        await repository.TryAddAsync(blocked, CancellationToken.None);
        await repository.UpdateAsync(blocked.WithStatus(AccountStatus.Disabled, Start.AddDays(3)), 1, CancellationToken.None);
        var store = new IdentityAccountStore(repository);

        var all = await store.SearchAsync(new AccountQuery(), new PageRequest(1, 2), CancellationToken.None);
        var active = await store.SearchAsync(new AccountQuery(IsBlocked: false), new PageRequest(), CancellationToken.None);
        var disabled = await store.SearchAsync(new AccountQuery(IsBlocked: true), new PageRequest(), CancellationToken.None);

        Assert.Equal(3, all.Info.TotalItems);
        Assert.Equal(2, all.Info.TotalPages);
        Assert.Equal("NewOne", all.Items[0].Nickname);
        Assert.Equal("Middle", all.Items[1].Nickname);
        Assert.Equal(2, active.Info.TotalItems);
        var only = Assert.Single(disabled.Items);
        Assert.True(only.IsBlocked);
        Assert.Equal(AccountState.Disabled, only.EffectiveState);
        Assert.Equal(3, await store.CountAsync(CancellationToken.None));
        Assert.Equal(1, await store.CountBlockedAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Nicknames_ResolveThroughIdentityAndSkipUnknown()
    {
        var repository = await RepositoryWithThreeAccountsAsync();
        var store = new IdentityAccountStore(repository);
        var owl = RunXAccountId.ToGuid(2UL);

        var nicknames = await store.GetNicknamesAsync([owl, Guid.NewGuid(), owl], CancellationToken.None);

        Assert.Single(nicknames);
        Assert.Equal("Owl", nicknames[owl]);
    }

    [Fact]
    public async Task Upsert_IsRejectedWithoutTouchingIdentity()
    {
        var repository = await RepositoryWithThreeAccountsAsync();
        var store = new IdentityAccountStore(repository);
        var account = (await store.GetAsync(RunXAccountId.ToGuid(1UL), CancellationToken.None))!;

        await Assert.ThrowsAsync<NotSupportedException>(() => store.UpsertAsync(account.WithBlocked(true, Start), CancellationToken.None));

        Assert.Equal(AccountStatus.Active, (await repository.FindByIdAsync(new AccountId(1UL), CancellationToken.None))!.Status);
        Assert.Equal(3, await store.CountAsync(CancellationToken.None));
    }

    [Fact]
    public async Task EmptyStore_ReturnsEmptyPagesAndZeroCounts()
    {
        var store = new IdentityAccountStore(new InMemoryAccountRepository());

        Assert.Equal(0, await store.CountAsync(CancellationToken.None));
        Assert.Equal(0, await store.CountBlockedAsync(CancellationToken.None));
        Assert.Empty((await store.SearchAsync(new AccountQuery(), new PageRequest(), CancellationToken.None)).Items);
        Assert.Empty(await store.GetNicknamesAsync([RunXAccountId.ToGuid(1UL)], CancellationToken.None));
    }

    // Перечисление идёт страницами по 512: проверяем границу на полной и неполной странице.
    [Fact]
    public async Task ListAsync_FollowsPageSizeBoundary()
    {
        var repository = new InMemoryAccountRepository();
        for (var index = 1UL; index <= IdentityAccountStore.PageSize + 1; index++)
        {
            await repository.TryAddAsync(Create(index, "Player" + index, Start), CancellationToken.None);
        }

        var store = new IdentityAccountStore(repository);

        Assert.Equal(IdentityAccountStore.PageSize + 1, await store.CountAsync(CancellationToken.None));
        Assert.Equal(IdentityAccountStore.PageSize + 1,
            (await store.SearchAsync(new AccountQuery(), new PageRequest(1, PageRequest.MaxSize), CancellationToken.None)).Info.TotalItems);
    }

    private static async Task<InMemoryAccountRepository> RepositoryWithThreeAccountsAsync()
    {
        var repository = new InMemoryAccountRepository();
        await repository.TryAddAsync(Create(1, "Whale", Start), CancellationToken.None);
        await repository.TryAddAsync(Create(2, "Owl", Start.AddDays(1)), CancellationToken.None);
        await repository.TryAddAsync(Create(FoxId, "Fox", Start.AddDays(2)), CancellationToken.None);
        return repository;
    }

    private static IdentityAccount Create(ulong id, string nickname, DateTimeOffset createdAt) =>
        IdentityAccount.Create(new AccountId(id), Nickname.Create(nickname), createdAt);
}
