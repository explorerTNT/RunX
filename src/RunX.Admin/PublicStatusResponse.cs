using RunX.Admin.Domain;

namespace RunX.Admin;

/// <summary>
/// Ответ <c>GET /runx/public/status</c>: только агрегаты, без идентификаторов, ников и адресов.
/// </summary>
/// <param name="UpdatedAt">Момент расчёта агрегатов в UTC (ISO 8601, с буквами <c>Z</c>).</param>
/// <param name="Accounts">Всего аккаунтов RunX.</param>
/// <param name="ConsolesOnline">Консолей, обращавшихся за последние две минуты.</param>
/// <param name="ConsolesTotal">Всего профилей консолей.</param>
/// <param name="Rooms">Открытые комнаты по имени конфигурации комнаты.</param>
/// <param name="Searching">Заявки подбора в работе по имени конфигурации подбора.</param>
public sealed record PublicStatusResponse(
    DateTime UpdatedAt,
    int Accounts,
    int ConsolesOnline,
    int ConsolesTotal,
    IReadOnlyList<GameRoomGroup> Rooms,
    IReadOnlyList<GameSearchGroup> Searching);
