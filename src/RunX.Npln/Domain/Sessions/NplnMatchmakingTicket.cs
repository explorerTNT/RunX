using Nn.Npln.Matchmaking.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Билет публичного подбора. Билет остаётся в SEARCHING, пока пул не собрался полностью:
/// консоль отказывается начинать битву при неполном составе, поэтому готовая сессия выдаётся
/// всем билетам пула одновременно. Ожидающий поток снимается сигналом, когда билет получил конечное состояние.
/// </summary>
public sealed class NplnMatchmakingTicket
{
    private TaskCompletionSource _signal = CreateSignal();

    public NplnMatchmakingTicket(
        string tenant,
        string ownerUserName,
        string configName,
        string poolKey,
        IReadOnlyList<UserDefinition> definitions,
        DateTimeOffset now)
    {
        Tenant = tenant;
        OwnerUserName = ownerUserName;
        ConfigName = configName;
        PoolKey = poolKey;
        Definitions = definitions;
        Users = definitions.Select(definition => NplnSessionNames.UserOf(definition.User)).ToArray();
        CreatedAt = now;
        ChangedAt = now;
    }

    public string Id { get; } = NplnSessionNames.NewId();

    public string Tenant { get; }

    /// <summary>Игрок, создавший билет. Только он отслеживает и отменяет его.</summary>
    public string OwnerUserName { get; }

    public string ConfigName { get; }

    public string PoolKey { get; }

    /// <summary>Игроки билета с конкретными именами, в порядке запроса. Первый ведёт очередь.</summary>
    public IReadOnlyList<UserDefinition> Definitions { get; }

    public IReadOnlyList<string> Users { get; }

    public MatchmakingTicket.Types.State State { get; private set; } = MatchmakingTicket.Types.State.Searching;

    public string? RoomId { get; set; }

    /// <summary>Число открытых потоков отслеживания.</summary>
    public int Waiters { get; set; }

    public bool IsWaiting => Waiters > 0;

    /// <summary>Кому выдаётся токен: игроки билета и те, кто доверил вызывающему действовать за себя.</summary>
    public HashSet<string> Recipients { get; set; } = new(StringComparer.Ordinal);

    public IReadOnlyList<string> Include { get; set; } = [];

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset ChangedAt { get; private set; }

    public string Name => NplnSessionNames.MatchmakingTicket(Tenant, Id);

    public bool IsTerminal => State is not (MatchmakingTicket.Types.State.Searching or MatchmakingTicket.Types.State.Placing);

    /// <summary>Завершается, когда билет получил конечное состояние.</summary>
    public Task Completion => _signal.Task;

    /// <summary>Переводит билет в конечное состояние и снимает ожидание.</summary>
    public void Settle(MatchmakingTicket.Types.State state, DateTimeOffset now)
    {
        State = state;
        ChangedAt = now;
        _signal.TrySetResult();
    }

    public void Touch(DateTimeOffset now) => ChangedAt = now;

    /// <summary>Сообщение без комнаты: состояния SEARCHING, PLACING и все конечные.</summary>
    public MatchmakingTicket Describe(MatchmakingTicket.Types.State state)
    {
        var ticket = new MatchmakingTicket
        {
            Name = Name,
            MatchmakingConfig = NplnSessionNames.MatchmakingConfig(Tenant, ConfigName),
            State = state,
        };
        ticket.UserDefinitions.AddRange(Definitions);
        return ticket;
    }

    private static TaskCompletionSource CreateSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
