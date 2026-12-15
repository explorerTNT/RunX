using RunX.Admin.Domain;
using RunX.Admin.DomainServices;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Проверки поиска аккаунтов: подстрока ника и начало идентификатора без учёта регистра,
/// фильтры по роли и состоянию, сортировка и ограничение размера страницы.
/// </summary>
public sealed class AccountQueriesTests
{
    private readonly AdminTestStack _stack = new();

    [Fact]
    public async Task Search_FindsByNicknameAndByIdPrefixIgnoringCase()
    {
        var fox = await _stack.AddAccountAsync("Хитрый Лис");
        await _stack.AddAccountAsync("Сова");
        var queries = new AccountQueries(_stack.Accounts);

        var byNickname = await queries.SearchAsync(AccountQuery.Normalize("ЛИС", null, null), new PageRequest(), CancellationToken.None);
        Assert.Equal(fox.Id, Assert.Single(byNickname.Items).Id);

        var byIdPrefix = await queries.SearchAsync(AccountQuery.Normalize(fox.Id.ToString("N")[..8].ToUpperInvariant(), null, null), new PageRequest(), CancellationToken.None);
        Assert.Equal(fox.Id, Assert.Single(byIdPrefix.Items).Id);

        var none = await queries.SearchAsync(AccountQuery.Normalize("кит", null, null), new PageRequest(), CancellationToken.None);
        Assert.Empty(none.Items);
    }

    [Fact]
    public async Task Search_FiltersByRoleAndState()
    {
        await _stack.AddAccountAsync("А", role: AccountRole.Moderator);
        await _stack.AddAccountAsync("Б", blocked: true);
        await _stack.AddAccountAsync("В");
        var queries = new AccountQueries(_stack.Accounts);

        var moderators = await queries.SearchAsync(new AccountQuery(Role: AccountRole.Moderator), new PageRequest(), CancellationToken.None);
        Assert.Equal("А", Assert.Single(moderators.Items).Nickname);

        var blocked = await queries.SearchAsync(new AccountQuery(IsBlocked: true), new PageRequest(), CancellationToken.None);
        Assert.Equal("Б", Assert.Single(blocked.Items).Nickname);

        var active = await queries.SearchAsync(new AccountQuery(IsBlocked: false), new PageRequest(), CancellationToken.None);
        Assert.Equal(2, active.Info.TotalItems);
    }

    [Fact]
    public async Task Search_PaginatesAndOrdersByCreationDescending()
    {
        for (var index = 0; index < 12; index++)
        {
            _stack.Clock.Advance(TimeSpan.FromMinutes(1));
            await _stack.AddAccountAsync("Игрок" + index);
        }

        var queries = new AccountQueries(_stack.Accounts);
        var first = await queries.SearchAsync(new AccountQuery(), new PageRequest(1, 5), CancellationToken.None);
        var second = await queries.SearchAsync(new AccountQuery(), new PageRequest(2, 5), CancellationToken.None);

        Assert.Equal(12, first.Info.TotalItems);
        Assert.Equal(3, first.Info.TotalPages);
        Assert.Equal(5, first.Items.Count);
        Assert.Equal("Игрок11", first.Items[0].Nickname);
        Assert.Equal("Игрок7", first.Items[^1].Nickname);
        Assert.Equal("Игрок6", second.Items[0].Nickname);
    }

    [Fact]
    public void Normalize_TruncatesLongSearchAndKeepsPageWithinLimits()
    {
        var query = AccountQuery.Normalize(new string('x', 500), null, null);

        Assert.Equal(AccountQuery.MaxSearchLength, query.Search!.Length);
        Assert.Equal(PageRequest.MaxSize, new PageRequest(0, 10_000).Size);
        Assert.Equal(1, new PageRequest(-5, 0).Number);
    }

    [Fact]
    public async Task GetNicknames_SkipsUnknownIdentifiers()
    {
        var account = await _stack.AddAccountAsync("Волк");
        var queries = new AccountQueries(_stack.Accounts);

        var nicknames = await queries.GetNicknamesAsync([account.Id, Guid.NewGuid(), account.Id], CancellationToken.None);

        Assert.Single(nicknames);
        Assert.Equal("Волк", nicknames[account.Id]);
    }
}
