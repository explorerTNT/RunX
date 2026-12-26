namespace RunX.Admin.Domain;

/// <summary>
/// Счётчики для обзора: сколько всего аккаунтов и профилей консоли, сколько консолей в сети,
/// комнат открыто и заявок NPLN в работе, а также устройств и разрешений из временных хранилищ панели.
/// </summary>
/// <param name="Accounts">Всего аккаунтов RunX.</param>
/// <param name="BlockedAccounts">Заблокированных аккаунтов.</param>
/// <param name="Devices">Всего устройств.</param>
/// <param name="RevokedDevices">Отозванных устройств.</param>
/// <param name="ActiveSessions">Действующих сессий.</param>
/// <param name="ActiveTickets">Действующих билетов.</param>
/// <param name="OpenRooms">Открытых комнат.</param>
/// <param name="Consoles">Всего профилей консоли.</param>
/// <param name="OnlineConsoles">Профилей консоли, обращавшихся за последние две минуты.</param>
/// <param name="MatchmakingTickets">Заявок NPLN в работе.</param>
public sealed record ServerCounters(
    int Accounts,
    int BlockedAccounts,
    int Devices,
    int RevokedDevices,
    int ActiveSessions,
    int ActiveTickets,
    int OpenRooms,
    int Consoles,
    int OnlineConsoles,
    int MatchmakingTickets);
