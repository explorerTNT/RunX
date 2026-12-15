using RunX.Admin.Domain;

namespace RunX.Admin;

/// <summary>Счётчики в ответе <c>GET /admin/api/status</c>.</summary>
/// <param name="Accounts">Всего аккаунтов.</param>
/// <param name="BlockedAccounts">Заблокированных аккаунтов.</param>
/// <param name="Devices">Всего устройств.</param>
/// <param name="RevokedDevices">Отозванных устройств.</param>
/// <param name="ActiveSessions">Действующих сессий.</param>
/// <param name="ActiveTickets">Действующих билетов.</param>
/// <param name="OpenRooms">Открытых комнат.</param>
public sealed record AdminCountersResponse(
    int Accounts,
    int BlockedAccounts,
    int Devices,
    int RevokedDevices,
    int ActiveSessions,
    int ActiveTickets,
    int OpenRooms)
{
    /// <summary>Собирает ответ из счётчиков домена.</summary>
    public static AdminCountersResponse From(ServerCounters counters)
    {
        ArgumentNullException.ThrowIfNull(counters);
        return new AdminCountersResponse(
            counters.Accounts,
            counters.BlockedAccounts,
            counters.Devices,
            counters.RevokedDevices,
            counters.ActiveSessions,
            counters.ActiveTickets,
            counters.OpenRooms);
    }
}
