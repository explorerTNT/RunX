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
/// не меняя, и разбивает их по конфигурациям для публичного статуса; поиск игрока по проверенному
/// токену отмечает обращение консоли в записи профиля (не чаще раза в промежуток), непривязанный
/// профиль игроком не становится и не отмечается.
/// </summary>
public sealed class NplnGameActivityTests
{
    private const string Tenant = "tenants/t-dce9377b-lp1";
    private const string Caller = "u-player";

    private static readonly DateTimeOffset Start = new(2031, 6, 7, 8, 9, 10, TimeSpan.Zero);

    private static readonly GameRoomGroup[] NoRooms = [];

    private static readonly GameSearchGroup[] NoSearches = [];

    [Fact]
    public async Task Activity_CountsOpenRoomsAndTicketsInWork()
    {
        var store = Store();
        var activity = new NplnGameActivity(store);
        var call = new NplnCall(Tenant, Caller, "0123456789abcdef", "trace-1");

        AssertActivity(await activity.GetAsync(CancellationToken.None), 0, 0, NoRooms, NoSearches);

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

        AssertActivity(
            await activity.GetAsync(CancellationToken.None),
            3,
            1,
            [new GameRoomGroup("private_match_config", 1)],
            NoSearches);

        // Завершённая комната не считается открытой; отменённый билет создания уносит свою комнату.
        store.Transact(state =>
        {
            state.Rooms.All.First().State = GameSession.Types.State.Terminated;
            return true;
        });
        store.Transact(state => state.Creation.Cancel(ticket, Caller));

        AssertActivity(
            await activity.GetAsync(CancellationToken.None),
            1,
            0,
            [new GameRoomGroup("private_match_config", 0)],
            NoSearches);
    }

    [Fact]
    public async Task Activity_BreaksRoomsAndSearchesDownByConfig()
    {
        var store = Store();
        var activity = new NplnGameActivity(store);
        var call = new NplnCall(Tenant, Caller, "0123456789abcdef", "trace-1");
        store.Transact(state =>
        {
            // Порядок создания намеренно не алфавитный: группы идут в порядке имён конфигураций.
            var regular = state.Rooms.Create(Tenant, null, "regular_match_config");
            var privateMatch = state.Rooms.Create(Tenant, null, "private_match_config");
            var bare = state.Rooms.Create(Tenant, null, string.Empty);
            regular.Seat("u-one", null, "s-1", state.Now);
            regular.Seat("u-two", null, "s-2", state.Now);
            regular.Seat("u-three", null, "s-3", state.Now);
            privateMatch.Seat(Caller, null, "s-4", state.Now);
            bare.Seat("u-bare", null, "s-5", state.Now);
            state.Rooms.Create(Tenant, null, "regular_match_config").State = GameSession.Types.State.Terminated;
            return true;
        });
        var searching = store.Transact(state => new[]
        {
            Ticket(state, call, "regular_match_config"),
            Ticket(state, call, "regular_match_config"),
            Ticket(state, call, "private_match_config"),
        }).Value;

        GameRoomGroup[] rooms =
        [
            new(string.Empty, 1),
            new("private_match_config", 1),
            new("regular_match_config", 3),
        ];

        // Билет считается в работе только под открытым потоком отслеживания; завершённая комната не открыта.
        AssertActivity(await activity.GetAsync(CancellationToken.None), 3, 0, rooms, NoSearches);

        foreach (var ticket in searching)
        {
            store.Transact(state => state.Matching.OpenTracking(ticket.Name, Caller, [], []));
        }

        // Две комнаты подбора открылись в состоянии, но матч ещё не собрался: их игроки считаются ищущими,
        // а не сидящими в комнате.
        AssertActivity(
            await activity.GetAsync(CancellationToken.None),
            5,
            3,
            rooms,
            [new GameSearchGroup("private_match_config", 1), new GameSearchGroup("regular_match_config", 2)]);
    }

    private static MatchmakingTicket Ticket(NplnSessionState state, NplnCall call, string config) =>
        state.Matching.Create(call, new CreateMatchmakingTicketRequest
        {
            Parent = Tenant,
            MatchmakingTicket = new MatchmakingTicket
            {
                MatchmakingConfig = Tenant + "/matchmakingConfigs/" + config,
                UserDefinitions = { new UserDefinition { User = NplnSessionNames.User(Tenant, Caller) } },
            },
        });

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

    // Разбиения сравниваются по элементам: записи с разными экземплярами пустых списков не равны.
    private static void AssertActivity(
        GameActivity activity,
        int activeRooms,
        int matchmakingTickets,
        IEnumerable<GameRoomGroup> rooms,
        IEnumerable<GameSearchGroup> searching)
    {
        Assert.Equal(activeRooms, activity.ActiveRooms);
        Assert.Equal(matchmakingTickets, activity.MatchmakingTickets);
        Assert.Equal(rooms, activity.Rooms);
        Assert.Equal(searching, activity.Searching);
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
