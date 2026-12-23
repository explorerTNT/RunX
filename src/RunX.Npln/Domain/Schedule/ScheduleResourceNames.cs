using System.Globalization;

namespace RunX.Npln.Domain;

/// <summary>
/// Имена ресурсов расписаний, фестивалей, таблиц лидеров и счётчиков. Игра разбирает каждое имя и аварийно
/// завершается (2162-0001), если имя не разобралось, поэтому имена собираются только здесь, одной формой.
/// </summary>
public static class ScheduleResourceNames
{
    /// <summary>Цель расписания, если игра её не назвала.</summary>
    public const string DefaultTarget = "default";

    private const string TenantPrefix = "tenants/";

    /// <summary>Идентификатор цели расписания из имени, которое прислала игра: последний сегмент.</summary>
    public static string TargetId(string? requested)
    {
        var id = NplnNames.LastSegment(requested ?? string.Empty);
        return IsSegment(id) ? id : DefaultTarget;
    }

    /// <summary>tenants/{t}/targets/{x}.</summary>
    public static string Target(string tenant, string? requested) => tenant + "/targets/" + TargetId(requested);

    /// <summary>tenants/{t}/targets/{x}/vsSchedules/{s}.</summary>
    public static string VsSchedule(string target, RotationWindow window) => target + "/vsSchedules/" + window.Stamp;

    /// <summary>tenants/{t}/targets/{x}/vsParams/{p}.</summary>
    public static string VsParams(string target) => target + "/vsParams/current";

    /// <summary>tenants/{t}/targets/{x}/coopSchedules/{s}.</summary>
    public static string CoopSchedule(string target, string shiftId) => target + "/coopSchedules/" + shiftId;

    /// <summary>tenants/{t}/targets/{x}/leagueSchedules/{s}.</summary>
    public static string LeagueSchedule(string target, string eventId) => target + "/leagueSchedules/" + eventId;

    /// <summary>Слот вызова, нумерация с единицы.</summary>
    public static string LeagueSlot(string leagueSchedule, int number) => leagueSchedule + "/slots/" + number.ToString(CultureInfo.InvariantCulture);

    /// <summary>tenants/{t}/seasonSchedules/{s}.</summary>
    public static string SeasonSchedule(string tenant, SeasonRotationWindow season) => tenant + "/seasonSchedules/" + season.Window.Stamp;

    /// <summary>tenants/{t}/fests/{f}.</summary>
    public static string Fest(string tenant, string festId) => tenant + "/fests/" + festId;

    /// <summary>tenants/{t}/festSchedules/{s}.</summary>
    public static string FestSchedule(string tenant, string festId) => tenant + "/festSchedules/" + festId;

    /// <summary>{f} из имени tenants/{t}/fests/{f}/... ; пусто, если имени нет.</summary>
    public static string FestIdOf(string? name)
    {
        var segments = (name ?? string.Empty).Split('/');
        for (var i = 0; i + 1 < segments.Length; i++)
        {
            if (segments[i] == "fests")
            {
                return segments[i + 1];
            }
        }

        return string.Empty;
    }

    /// <summary>tenants/{t}/holders/{u}.</summary>
    public static string Holder(string tenant, string userName) => tenant + "/holders/" + userName;

    /// <summary>tenants/{t}/users/{u}.</summary>
    public static string User(string tenant, string userName) => tenant + "/users/" + userName;

    /// <summary>tenants/{t}/{chart}.</summary>
    public static string Chart(string tenant, string chart) => tenant + "/" + chart;

    /// <summary>tenants/{t}/{chart}/scores/{u}.</summary>
    public static string RankScore(string tenant, string chart, string userName) => Chart(tenant, chart) + "/scores/" + userName;

    /// <summary>tenants/{t}/{chart}/quantiles/{n}.</summary>
    public static string Quantile(string tenant, string chart, int number) => Chart(tenant, chart) + "/quantiles/" + number.ToString(CultureInfo.InvariantCulture);

    /// <summary>tenants/{t}/{season}.</summary>
    public static string Season(string tenant, string season) => tenant + "/" + season;

    /// <summary>
    /// Убирает префикс тенанта: tenants/{x}/rest даёт rest, псевдоним tenants/current/ тоже.
    /// Так игра называет таблицы и счётчики, а хранилище знает их без тенанта.
    /// </summary>
    public static string WithoutTenant(string? name)
    {
        var text = (name ?? string.Empty).Trim();
        if (text.StartsWith(TenantPrefix, StringComparison.Ordinal))
        {
            var rest = text[TenantPrefix.Length..];
            var slash = rest.IndexOf('/');
            if (slash >= 0)
            {
                text = rest[(slash + 1)..];
            }
        }

        return text.Trim('/');
    }

    /// <summary>Имя игрока или цели, безопасное в пути ресурса.</summary>
    public static bool IsSegment(string? segment) =>
        segment is { Length: > 0 and <= 128 } && segment.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.');
}
