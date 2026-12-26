using Nn.Npln.Matchmaking.V1;
using RunX.Admin.Domain;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServices.Ports;
using RunX.Identity.Domain;
using RunX.Npln.Adapters;
using RunX.Npln.Adapters.Sessions;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Sessions;
using RunX.Npln.Ports.Sessions;

namespace RunX.NplnTests;

/// <summary>
/// Обзор панели из состояния NPLN: активность считает открытые комнаты и заявки в работе, ничего
/// не меняя; поиск игрока по проверенному токену отмечает обращение консоли в записи профиля
/// (не чаще раза в промежуток), непривязанный профиль игроком не становится и не отмечается.
/// </summary>
public sealed class NplnGameActivityTests
{
    private const string Tenant = "tenants/t-dce9377b-lp1";

    private static readonly DateTimeOffset Start = new(2031, 6, 7, 8, 9, 10, TimeSpan.Zero);

    [Fact]
    public async Task Activity_CountsOpenRoomsAndTicketsInWork()
    {
        var store = Store();
        var activity = new NplnGameActivity(store);
        var call = new NplnCall(Tenant, "u-player", "0123456789abcdef", "trace-1");

        Assert.Equal(new GameActivity(0, 0), await activity.GetAsync(CancellationToken.None));

        store.Transact(state =>
        {
            state.Rooms.Create(Tenant, null, "private_match_config");
            state.Rooms.Create(Tenant, null, "private_match_config");
            return true;
        });
        var ticket = store.Transact(state => state.Creation.Begin(call, new CreateGameSessionCreationTicketRequest
        {
            Parent = Tenant,
            GameSessionCreationTicket = new GameSessionCreationTicket { MatchmakingConfig = Tenant + "/matchmakingConfigs/private_match_config" },
        })).Value.Name;

        Assert.Equal(new GameActivity(3, 1), await activity.GetAsync(CancellationToken.None));

        // Завершённая комната не считается открытой; отменённый билет создания уносит свою комнату.
        store.Transact(state =>
        {
            state.Rooms.All.First().State = GameSession.Types.State.Terminated;
            return true;
        });
        store.Transact(state => state.Creation.Cancel(ticket, "u-player"));

        Assert.Equal(new GameActivity(1, 0), await activity.GetAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Activity_ReadEmitsNoEvents()
    {
        var store = Store();
        store.Transact(state =>
        {
            state.Rooms.Create(Tenant, null, "private_match_config");
            return true;
        });

        var update = store.Transact(state => new GameActivity(state.Rooms.All.Count(), 0));

        Assert.Empty(update.Events);
        Assert.Equal(1, update.Value.ActiveRooms);
    }

    [Fact]
    public async Task PlayerDirectory_MarksLastSeenOnVerifiedLookup_Throttled()
    {
        var clock = new ManualClock(Start);
        var store = new InMemoryBaasAccountStore();
        var externalId = "0123456789abcdef";
        await store.TryAddUserAsync(
            BaasUser.CreateLinked(externalId, new AccountId(0x5A5A5A5A5A5A5A5AUL), "runx:na:0000000000000001", "SW-0000-0000-0000", Start),
            CancellationToken.None);
        var directory = new RunXPlayerDirectory(store, new SystemConsoleDigest(), clock);

        clock.UtcNow = Start.AddMinutes(5);
        var player = await directory.FindByExternalIdAsync(externalId, CancellationToken.None);

        Assert.NotNull(player);
        Assert.Equal(Start.AddMinutes(5), (await store.FindUserAsync(externalId, CancellationToken.None))!.LastSeenAt);

        // Отметка свежая: повторный поиск запись не меняет.
        clock.UtcNow = Start.AddMinutes(5).AddSeconds(10);
        await directory.FindByExternalIdAsync(externalId, CancellationToken.None);
        Assert.Equal(Start.AddMinutes(5), (await store.FindUserAsync(externalId, CancellationToken.None))!.LastSeenAt);
    }

    [Fact]
    public async Task PlayerDirectory_IgnoresTemporaryProfiles()
    {
        var store = new InMemoryBaasAccountStore();
        await store.TryAddUserAsync(BaasUser.CreateDevice("aaaaaaaaaaaaaaaa", Start), CancellationToken.None);
        var directory = new RunXPlayerDirectory(store, new SystemConsoleDigest(), new ManualClock(Start.AddDays(1)));

        Assert.Null(await directory.FindByExternalIdAsync("aaaaaaaaaaaaaaaa", CancellationToken.None));
        Assert.Equal(Start, (await store.FindUserAsync("aaaaaaaaaaaaaaaa", CancellationToken.None))!.LastSeenAt);
    }

    private static InMemoryNplnSessionStore Store()
    {
        var key = new NplnSessionKey();
        var policy = new NplnSessionPolicy(
            TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(30),
            TimeSpan.FromMinutes(30), TimeSpan.FromHours(1), 8, "sessions.runx.test", 7575);
        return new InMemoryNplnSessionStore(new ManualClock(Start), new NplnSessionTokenIssuer(key), policy);
    }

    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
