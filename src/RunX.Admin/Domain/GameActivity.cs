namespace RunX.Admin.Domain;

/// <summary>
/// Активность игрового сервера NPLN для обзора: открытые комнаты и заявки в работе,
/// общими числами и разбиением по конфигурациям. Разбиение нужно публичному статусу
/// «кто онлайн»: агрегаты без имён игроков и идентификаторов.
/// </summary>
/// <param name="ActiveRooms">Открытые комнаты: созданные хостом и собранные публичным подбором.</param>
/// <param name="MatchmakingTickets">Заявки NPLN в работе: отслеживаемые билеты подбора и билеты создания комнаты.</param>
/// <param name="Rooms">Открытые комнаты по имени конфигурации, в порядке имён.</param>
/// <param name="Searching">Заявки подбора в работе по имени конфигурации подбора, в порядке имён.</param>
public sealed record GameActivity(
    int ActiveRooms,
    int MatchmakingTickets,
    IReadOnlyList<GameRoomGroup> Rooms,
    IReadOnlyList<GameSearchGroup> Searching)
{
    /// <summary>Активность без разбиения по конфигурациям: только общие числа.</summary>
    public GameActivity(int activeRooms, int matchmakingTickets)
        : this(activeRooms, matchmakingTickets, [], [])
    {
    }
}
