namespace RunX.Npln.Domain.Content;

/// <summary>
/// Жалоба игрока на контент или другого игрока. Хранится для разбора модерацией и никогда не попадает
/// в журнал: причина и цель жалобы это пользовательский текст.
/// </summary>
public sealed record NplnScreeningReport(
    NplnScreeningReport.Origin Source,
    string Category,
    string Reason,
    string Language,
    string Target,
    string TargetType,
    double Weight,
    NplnValue.Map Context,
    DateTimeOffset Created)
{
    /// <summary>Служба, принявшая жалобу.</summary>
    public enum Origin
    {
        /// <summary>toyohr.v1.UserScreening: жалоба на игрока.</summary>
        Player = 0,

        /// <summary>ugcstore.v1.Screening: жалоба на контент.</summary>
        Content = 1,
    }
}
