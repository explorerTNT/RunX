using RunX.Admin.Adapters.Consoles;
using RunX.Admin.Adapters.Memory;
using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.AdminTests;

/// <summary>
/// Профили консоли над источником записей: ники берутся из хранилища аккаунтов, поиск идёт по нику
/// и началу идентификатора RunX, список идёт от недавних обращений, счётчики считают привязанные
/// и бывшие в сети за две минуты.
/// </summary>
public sealed class ConsoleProfileStoreTests
{
    private static readonly DateTimeOffset Start = new(2031, 4, 5, 6, 7, 8, TimeSpan.Zero);

    private static readonly ulong FoxId = 0x0123456789abcdefUL;

    [Fact]
    public async Task Search_ResolvesNicknamesFromAccountsAndOrdersByActivity()
    {
        var accounts = new InMemoryAccountStore();
        await accounts.UpsertAsync(new Account(RunXAccountId.ToGuid(FoxId), "Лис", AccountRole.User, false, Start, Start), CancellationToken.None);
        await accounts.UpsertAsync(new Account(RunXAccountId.ToGuid(7UL), "Сова", AccountRole.User, false, Start, Start), CancellationToken.None);
        var source = new RecordingSource();
        source.Add(new ConsoleProfileEntry(RunXAccountId.ToGuid(7UL), Start.AddDays(-2), Start.AddHours(-1)));
        source.Add(new ConsoleProfileEntry(null, Start.AddDays(-1), Start.AddMinutes(-1)));
        source.Add(new ConsoleProfileEntry(RunXAccountId.ToGuid(FoxId), Start.AddDays(-3), Start));
        source.Add(new ConsoleProfileEntry(RunXAccountId.ToGuid(99UL), Start.AddDays(-1), null));
        var store = new ConsoleProfileStore(source, accounts);

        var page = await store.SearchAsync(new ConsoleQuery(), new PageRequest(), CancellationToken.None);

        Assert.Equal(4, page.Info.TotalItems);
        Assert.Equal(new string?[] { "Лис", null, "Сова", null }, page.Items.Select(item => item.Nickname).ToArray());
        Assert.True(page.Items[1].IsLinked == false);
        Assert.Null(page.Items[3].Nickname);
        Assert.Equal(Start.AddDays(-1), page.Items[3].ActivityAt);
    }

    [Fact]
    public async Task Search_FiltersByNicknameIdentifierAndLink()
    {
        var store = await StoreWithThreeProfilesAsync();

        var byNickname = await store.SearchAsync(ConsoleQuery.Normalize("ЛИС", null), new PageRequest(), CancellationToken.None);
        var byHex = await store.SearchAsync(ConsoleQuery.Normalize("0123456789ab", null), new PageRequest(), CancellationToken.None);
        var unlinked = await store.SearchAsync(ConsoleQuery.Normalize(null, false), new PageRequest(), CancellationToken.None);
        var linked = await store.SearchAsync(ConsoleQuery.Normalize(null, true), new PageRequest(), CancellationToken.None);

        Assert.Equal("Лис", Assert.Single(byNickname.Items).Nickname);
        Assert.Equal("Лис", Assert.Single(byHex.Items).Nickname);
        Assert.False(Assert.Single(unlinked.Items).IsLinked);
        Assert.Equal(2, linked.Info.TotalItems);
        Assert.Empty((await store.SearchAsync(ConsoleQuery.Normalize("кит", null), new PageRequest(), CancellationToken.None)).Items);
    }

    [Fact]
    public async Task Search_Paginates()
    {
        var store = await StoreWithThreeProfilesAsync();

        var first = await store.SearchAsync(new ConsoleQuery(), new PageRequest(1, 2), CancellationToken.None);
        var second = await store.SearchAsync(new ConsoleQuery(), new PageRequest(2, 2), CancellationToken.None);

        Assert.Equal(2, first.Info.TotalPages);
        Assert.Equal(2, first.Items.Count);
        Assert.Equal("Сова", second.Items[0].Nickname);
    }

    [Fact]
    public async Task Counters_CountAllLinkedAndOnlineWithinWindow()
    {
        var store = await StoreWithThreeProfilesAsync();
        var now = Start.AddMinutes(1);

        Assert.Equal(3, await store.CountAsync(CancellationToken.None));
        Assert.Equal(2, await store.CountLinkedAsync(CancellationToken.None));

        // Лис обращался в Start (минуту назад), Сова час назад, временный профиль 90 секунд назад.
        Assert.Equal(2, await store.CountOnlineAsync(now, CancellationToken.None));
        Assert.Equal(0, await store.CountOnlineAsync(now.AddMinutes(5), CancellationToken.None));
    }

    // Источник отдаёт страницы до первой неполной: полная страница в 512 записей не заканчивает чтение.
    [Fact]
    public async Task SourceRead_FollowsPages()
    {
        var source = new RecordingSource();
        for (var index = 0; index < ConsoleProfileStore.SourcePageSize + 1; index++)
        {
            source.Add(new ConsoleProfileEntry(null, Start.AddMinutes(index), null));
        }

        var store = new ConsoleProfileStore(source, new InMemoryAccountStore());

        Assert.Equal(ConsoleProfileStore.SourcePageSize + 1, await store.CountAsync(CancellationToken.None));
        Assert.Equal(2, source.PagesRead);
        Assert.Equal(1, source.LastPageSize);
    }

    private static async Task<ConsoleProfileStore> StoreWithThreeProfilesAsync()
    {
        var accounts = new InMemoryAccountStore();
        await accounts.UpsertAsync(new Account(RunXAccountId.ToGuid(FoxId), "Лис", AccountRole.User, false, Start, Start), CancellationToken.None);
        await accounts.UpsertAsync(new Account(RunXAccountId.ToGuid(7UL), "Сова", AccountRole.User, false, Start, Start), CancellationToken.None);
        var source = new RecordingSource();
        source.Add(new ConsoleProfileEntry(RunXAccountId.ToGuid(FoxId), Start.AddDays(-3), Start));
        source.Add(new ConsoleProfileEntry(RunXAccountId.ToGuid(7UL), Start.AddDays(-2), Start.AddHours(-1)));
        source.Add(new ConsoleProfileEntry(null, Start.AddDays(-1), Start.AddSeconds(-30)));
        return new ConsoleProfileStore(source, accounts);
    }

    /// <summary>Источник с счётчиком прочитанных страниц и размером последней страницы.</summary>
    private sealed class RecordingSource : IConsoleProfileSource
    {
        private readonly List<ConsoleProfileEntry> _entries = [];

        public int PagesRead { get; private set; }

        public int LastPageSize { get; private set; }

        public void Add(ConsoleProfileEntry entry) => _entries.Add(entry);

        public Task<IReadOnlyList<ConsoleProfileEntry>> ListAsync(int offset, int limit, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PagesRead++;
            var page = _entries.Skip(offset).Take(limit).ToArray();
            LastPageSize = page.Length;
            return Task.FromResult<IReadOnlyList<ConsoleProfileEntry>>(page);
        }
    }
}
