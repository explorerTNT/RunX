namespace RunX.Admin.Domain;

/// <summary>
/// Заявки подбора в работе одной конфигурации подбора.
/// </summary>
/// <param name="Config">Имя конфигурации подбора: последний сегмент имени ресурса подбора.</param>
/// <param name="Tickets">Заявок в работе по этой конфигурации.</param>
public sealed record GameSearchGroup(string Config, int Tickets);
