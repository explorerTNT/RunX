namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Параметры, в которых живут комнаты: сроки токенов и комнат, адрес службы сессий, который
/// игра получает в документе сессии, и вместимость комнаты без конфигурации.
/// </summary>
public sealed record NplnSessionPolicy(
    TimeSpan SessionTokenLifetime,
    TimeSpan DelegationLifetime,
    TimeSpan AliasLifetime,
    TimeSpan RoomLifetime,
    TimeSpan TicketLifetime,
    TimeSpan TombstoneLifetime,
    int DefaultRoomCapacity,
    string SessionHost,
    int SessionPort);
