using Nn.Npln.Common;
using Nn.Npln.Matchmaking.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Билет создания комнаты. Создатель получает его в состоянии PENDING, а отслеживание переводит
/// его в SUCCEEDED: машина состояний игры должна увидеть переход, а не готовый результат.
/// Билет в PENDING уже несёт запрошенные свойства комнаты, как в ответе настоящей службы.
/// </summary>
public sealed class NplnCreationTicket(
    string tenant,
    string ownerUserName,
    string configName,
    IReadOnlyList<UserDefinition> definitions,
    MapValue? requestedProperties,
    string roomId,
    DateTimeOffset createdAt)
{
    public string Id { get; } = NplnSessionNames.NewId();

    public string Tenant { get; } = tenant;

    /// <summary>Игрок, создавший билет. Только он отслеживает и отменяет его.</summary>
    public string OwnerUserName { get; } = ownerUserName;

    public string ConfigName { get; } = configName;

    public string ConfigResource => ConfigName.Length == 0 ? string.Empty : NplnSessionNames.MatchmakingConfig(Tenant, ConfigName);

    /// <summary>Определение хоста с конкретным именем игрока.</summary>
    public IReadOnlyList<UserDefinition> Definitions { get; } = definitions;

    public MapValue? RequestedProperties { get; } = requestedProperties;

    public string RoomId { get; } = roomId;

    public GameSessionCreationTicket.Types.State State { get; private set; } = GameSessionCreationTicket.Types.State.Pending;

    /// <summary>Момент последнего изменения состояния.</summary>
    public DateTimeOffset ChangedAt { get; private set; } = createdAt;

    public string Name => NplnSessionNames.CreationTicket(Tenant, Id);

    /// <summary>Переводит билет в новое состояние.</summary>
    public void MoveTo(GameSessionCreationTicket.Types.State state, DateTimeOffset now)
    {
        State = state;
        ChangedAt = now;
    }

    /// <summary>Сообщение билета без комнаты: состояния PENDING (со свойствами), CANCELLED и FAILED.</summary>
    public GameSessionCreationTicket Describe(GameSessionCreationTicket.Types.State state)
    {
        var ticket = new GameSessionCreationTicket
        {
            Name = Name,
            MatchmakingConfig = ConfigResource,
            State = state,
        };
        ticket.UserDefinitions.AddRange(Definitions);
        if (state == GameSessionCreationTicket.Types.State.Pending && RequestedProperties is not null)
        {
            ticket.GameSession = new GameSession { Properties = NplnValues.Copy(RequestedProperties) };
        }

        return ticket;
    }

    /// <summary>Готовый билет: комната со списком участников и сессия хоста с токеном.</summary>
    public GameSessionCreationTicket Succeeded(GameSession session, MatchedUserSession matched)
    {
        var ticket = Describe(GameSessionCreationTicket.Types.State.Succeeded);
        ticket.GameSession = session;
        ticket.MatchedUserSessions.Add(matched);
        return ticket;
    }
}
