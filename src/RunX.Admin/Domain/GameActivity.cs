namespace RunX.Admin.Domain;

/// <summary>
/// Активность игрового сервера NPLN для обзора: открытые комнаты и заявки в работе.
/// </summary>
/// <param name="ActiveRooms">Открытые комнаты: созданные хостом и собранные публичным подбором.</param>
/// <param name="MatchmakingTickets">Заявки NPLN в работе: отслеживаемые билеты подбора и билеты создания комнаты.</param>
public sealed record GameActivity(int ActiveRooms, int MatchmakingTickets);
