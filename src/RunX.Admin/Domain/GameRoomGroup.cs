namespace RunX.Admin.Domain;

/// <summary>
/// Открытые комнаты одной конфигурации комнаты.
/// </summary>
/// <param name="Config">
/// Имя конфигурации комнаты: последний сегмент имени ресурса подбора, например
/// <c>private_match_config</c>. Пусто, если комната создана без конфигурации.
/// </param>
/// <param name="Players">Игроков во всех открытых комнатах этой конфигурации.</param>
public sealed record GameRoomGroup(string Config, int Players);
