namespace RunX.Npln.Domain;

/// <summary>
/// Имена таблиц лидеров и счётчиков, в которые попадает итог матча. Игра обращается к ним по тем же именам:
/// таблица categories/{режим}/seasons/{смена}, счётчик Big Run counters/BigRun/seasons/{смена}.
/// Части имени берутся из решения судьи, поэтому пропускаются только короткие и простые.
/// </summary>
public static class ResultCharts
{
    public const string BigRunMode = "BigRun";

    public const string LeagueCategory = "League";

    /// <summary>Таблица кооперативной смены или null, если итог не называет режим и смену.</summary>
    public static string? Coop(string mode, string shiftId) =>
        IsSegment(mode) && IsShift(shiftId) ? "categories/" + mode + "/seasons/" + shiftId : null;

    /// <summary>Общий счётчик Big Run или null, если итог не про Big Run.</summary>
    public static string? BigRunCounter(string mode, string shiftId) =>
        string.Equals(mode, BigRunMode, StringComparison.OrdinalIgnoreCase) ? "counters/" + BigRunMode + "/seasons/" + (IsShift(shiftId) ? shiftId : "current") : null;

    /// <summary>Таблица события Лиги по последнему сегменту идентификатора его части.</summary>
    public static string? League(string leaguePartId)
    {
        var segment = NplnNames.LastSegment((leaguePartId ?? string.Empty).Trim());
        return IsSegment(segment) ? "categories/" + LeagueCategory + "/seasons/" + segment : null;
    }

    private static bool IsSegment(string? value) =>
        value is { Length: > 0 and <= 32 } && value.All(char.IsAsciiLetterOrDigit);

    private static bool IsShift(string? value) => value is { Length: > 0 and <= 20 } && value.All(char.IsAsciiDigit);
}
