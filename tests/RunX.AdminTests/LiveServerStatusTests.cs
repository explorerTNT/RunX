using RunX.Admin.Adapters;
using RunX.Admin.Adapters.Consoles;
using RunX.Admin.Adapters.Memory;
using RunX.Admin.Domain;
using RunX.Admin.Ports;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Обзор из настоящих хранилищ: аккаунты считаются из хранилища аккаунтов, профили консоли из
/// источника записей, комнаты и заявки из активности игры, а устройства и сессии из временных
/// хранилищ панели; отказ хранилища даёт нездоровое состояние.
/// </summary>
public sealed class LiveServerStatusTests
{
    [Fact]
    public async Task GetStatus_CountsRealStoresAndGameActivity()
    {
        var clock = new FixedClock();
        var accounts = new InMemoryAccountStore();
        await accounts.UpsertAsync(new Account(Guid.NewGuid(), "Кит", AccountRole.User, false, clock.UtcNow, clock.UtcNow), CancellationToken.None);
        await accounts.UpsertAsync(new Account(Guid.NewGuid(), "Сова", AccountRole.User, true, clock.UtcNow, clock.UtcNow), CancellationToken.None);
        var consoles = new InMemoryConsoleProfileSource();
        consoles.Add(new ConsoleProfileEntry(null, clock.UtcNow.AddDays(-1), clock.UtcNow.AddMinutes(-1)));
        consoles.Add(new ConsoleProfileEntry(null, clock.UtcNow.AddDays(-2), clock.UtcNow.AddHours(-3)));
        var devices = new InMemoryDeviceStore();
        await devices.UpsertAsync(new Device(Guid.NewGuid(), Guid.NewGuid(), clock.UtcNow, null), CancellationToken.None);
        var sessions = new InMemorySessionStore();
        await sessions.UpsertAsync(new Session(Guid.NewGuid(), Guid.NewGuid(), SessionKind.Ticket, clock.UtcNow, null), CancellationToken.None);
        var status = new LiveServerStatus(
            accounts,
            new ConsoleProfileStore(consoles, accounts),
            new FixedActivity(new GameActivity(3, 2)),
            devices,
            sessions,
            clock.UtcNow.AddHours(-1),
            clock);

        var result = await status.GetStatusAsync(CancellationToken.None);

        Assert.True(result.IsHealthy);
        Assert.Equal(LiveServerStatus.StorageDescription, result.Storage);
        Assert.Equal(TimeSpan.FromHours(1), result.Uptime);
        Assert.Equal(
            new ServerCounters(2, 1, 1, 0, 0, 1, 3, 2, 1, 2),
            result.Counters);
    }

    [Fact]
    public async Task GetStatus_ReportsUnhealthyWhenAStoreFails()
    {
        var clock = new FixedClock();
        var status = new LiveServerStatus(
            new ThrowingAccountStore(),
            new ConsoleProfileStore(new InMemoryConsoleProfileSource(), new InMemoryAccountStore()),
            new NoGameActivity(),
            new InMemoryDeviceStore(),
            new InMemorySessionStore(),
            clock.UtcNow,
            clock);

        var result = await status.GetStatusAsync(CancellationToken.None);

        Assert.False(result.IsHealthy);
        Assert.Equal(new ServerCounters(0, 0, 0, 0, 0, 0, 0, 0, 0, 0), result.Counters);
    }

    [Fact]
    public async Task NoGameActivity_ReturnsZeros()
    {
        var activity = await new NoGameActivity().GetAsync(CancellationToken.None);

        Assert.Equal(0, activity.ActiveRooms);
        Assert.Equal(0, activity.MatchmakingTickets);
        Assert.Empty(activity.Rooms);
        Assert.Empty(activity.Searching);
    }

    private sealed record FixedActivity(GameActivity Value) : IGameActivity
    {
        public Task<GameActivity> GetAsync(CancellationToken cancellationToken) => Task.FromResult(Value);
    }

    private sealed class ThrowingAccountStore : IAccountStore
    {
        public Task<Account?> GetAsync(Guid accountId, CancellationToken cancellationToken) => Task.FromResult<Account?>(null);

        public Task<Page<Account>> SearchAsync(AccountQuery query, PageRequest page, CancellationToken cancellationToken) =>
            Task.FromResult(Page<Account>.Empty(page));

        public Task<IReadOnlyDictionary<Guid, string>> GetNicknamesAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

        public Task<int> CountAsync(CancellationToken cancellationToken) => throw new InvalidOperationException("Хранилище недоступно.");

        public Task<int> CountBlockedAsync(CancellationToken cancellationToken) => Task.FromResult(0);

        public Task UpsertAsync(Account account, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
