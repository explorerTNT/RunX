namespace RunX.Admin.Domain;

/// <summary>
/// Счётчики для обзора: сколько всего аккаунтов и устройств, сколько разрешений действует
/// и комнат открыто.
/// </summary>
/// <param name="Accounts">Всего аккаунтов.</param>
/// <param name="BlockedAccounts">Заблокированных аккаунтов.</param>
/// <param name="Devices">Всего устройств.</param>
/// <param name="RevokedDevices">Отозванных устройств.</param>
/// <param name="ActiveSessions">Действующих сессий.</param>
/// <param name="ActiveTickets">Действующих билетов.</param>
/// <param name="OpenRooms">Открытых комнат.</param>
public sealed record ServerCounters(
    int Accounts,
    int BlockedAccounts,
    int Devices,
    int RevokedDevices,
    int ActiveSessions,
    int ActiveTickets,
    int OpenRooms);
