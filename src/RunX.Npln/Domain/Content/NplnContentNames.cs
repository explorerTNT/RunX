namespace RunX.Npln.Domain.Content;

/// <summary>
/// Имена ресурсов служб записей игрока. Игра разбирает каждое полученное имя и аварийно завершается
/// (2162-0001), если имя не разобралось, поэтому имена собираются только здесь, одной формой,
/// и всегда под настоящим тенантом: псевдоним tenants/current игра присылает, но получать готовые
/// имена с псевдонимом она не должна.
/// </summary>
public static class NplnContentNames
{
    private const string Documents = "/documents/";
    private const int MaxSegmentLength = 128;

    /// <summary>Наибольшая длина пути документа под documents.</summary>
    public const int MaxPathLength = 1024;

    /// <summary>Имя документа: tenants/{t}/documents/{path}.</summary>
    public static string Document(string tenant, string path) => tenant + Documents + path;

    /// <summary>Облачное сохранение игрока: tenants/{t}/saveRecords/{user}.</summary>
    public static string SaveRecord(string tenant, string userName) => tenant + "/saveRecords/" + userName;

    public static string User(string tenant, string userName) => tenant + "/users/" + userName;

    /// <summary>Ресурс игрока внутри коллекции: tenants/{t}/users/{user}/{collection}/{id}.</summary>
    public static string UserItem(string tenant, string userName, string collection, string id) => User(tenant, userName) + "/" + collection + "/" + id;

    /// <summary>Снимок профиля: tenants/{t}/users/{user}/snapshots/{id}.</summary>
    public static string Snapshot(string tenant, string userName, string id) => UserItem(tenant, userName, "snapshots", id);

    /// <summary>Коллекция снимков профиля: tenants/{t}/users/{user}/snapshots.</summary>
    public static string Snapshots(string tenant, string userName) => User(tenant, userName) + "/snapshots";

    /// <summary>Испытание Anarchy Series: tenants/{t}/users/{user}/bankaraChallenges/{id}.</summary>
    public static string BankaraChallenge(string tenant, string userName, string id) => UserItem(tenant, userName, "bankaraChallenges", id);

    /// <summary>Измерение силы фестиваля: tenants/{t}/users/{user}/festPowerMeasurements/{id}.</summary>
    public static string FestPowerMeasurement(string tenant, string userName, string id) => UserItem(tenant, userName, "festPowerMeasurements", id);

    /// <summary>Измерение силы Anarchy: tenants/{t}/users/{user}/bankaraPowerMeasurements/{id}.</summary>
    public static string BankaraPowerMeasurement(string tenant, string userName, string id) => UserItem(tenant, userName, "bankaraPowerMeasurements", id);

    /// <summary>Измерение силы испытания: tenants/{t}/users/{user}/leaguePowerMeasurements/{id}.</summary>
    public static string LeaguePowerMeasurement(string tenant, string userName, string id) => UserItem(tenant, userName, "leaguePowerMeasurements", id);

    /// <summary>Измерение силы оружия: tenants/{t}/users/{user}/weaponPowerMeasurements/{weaponId}.</summary>
    public static string WeaponPowerMeasurement(string tenant, string userName, int weaponId) =>
        UserItem(tenant, userName, "weaponPowerMeasurements", weaponId.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>Жалоба: tenants/{t}/reports/{id}.</summary>
    public static string Report(string tenant, string id) => tenant + "/reports/" + id;

    /// <summary>Код сценария Salmon Run: tenants/{t}/coopScenarioCodes/{code}.</summary>
    public static string CoopScenarioCode(string tenant, string code) => tenant + "/coopScenarioCodes/" + code;

    /// <summary>Код повтора битвы: tenants/{t}/replayCodes/{code}.</summary>
    public static string ReplayCode(string tenant, string code) => tenant + "/replayCodes/" + code;

    /// <summary>Тег отряда: tenants/{t}/tags/{id}.</summary>
    public static string Tag(string tenant, string id) => tenant + "/tags/" + id;

    /// <summary>Короткое имя документа: {parent}/documentShortAliases/{code}.</summary>
    public static string DocumentShortAlias(string parent, string code) => parent.TrimEnd('/') + "/documentShortAliases/" + code;

    /// <summary>Последний сегмент имени ресурса.</summary>
    public static string LastSegment(string? name) => NplnNames.LastSegment(name ?? string.Empty);

    /// <summary>
    /// Путь документа из имени tenants/{t}/documents/{path}. Тенант может быть псевдонимом current.
    /// Путь обязан быть непустым, без пустых сегментов и не длиннее предела.
    /// </summary>
    public static string DocumentPath(string? name, NplnTenant tenant)
    {
        var index = name?.IndexOf(Documents, StringComparison.Ordinal) ?? -1;
        if (name is null || index < 0 || !name.StartsWith("tenants/", StringComparison.Ordinal))
        {
            throw NplnContentException.InvalidArgument("not a document name");
        }

        RequireTenant(name[..index], tenant);
        var path = name[(index + Documents.Length)..];
        RequirePath(path);
        return path;
    }

    /// <summary>
    /// Родитель запроса: путь под documents или пустая строка для всего хранилища.
    /// tenants/current/documents и tenants/current/documents/ означают всё хранилище.
    /// </summary>
    public static string QueryParent(string? name, NplnTenant tenant)
    {
        var trimmed = (name ?? string.Empty).TrimEnd('/');
        var index = trimmed.IndexOf("/documents", StringComparison.Ordinal);
        if (index < 0)
        {
            return string.Empty;
        }

        RequireTenant(trimmed[..index], tenant);
        var parent = trimmed[(index + "/documents".Length)..].TrimStart('/');
        if (parent.Length > 0)
        {
            RequirePath(parent);
        }

        return parent;
    }

    /// <summary>
    /// Идентификатор, который игра предлагает сама и который попадает в путь документа и в имя ресурса
    /// (номер испытания, тег, расписание). Пропускаются только буквы, цифры, точка, дефис и подчёркивание.
    /// </summary>
    public static string RequireSegment(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > MaxSegmentLength)
        {
            throw NplnContentException.InvalidArgument("bad identifier");
        }

        foreach (var symbol in value)
        {
            if (!(char.IsAsciiLetterOrDigit(symbol) || symbol is '.' or '-' or '_'))
            {
                throw NplnContentException.InvalidArgument("bad identifier");
            }
        }

        return value;
    }

    private static void RequireTenant(string spelled, NplnTenant tenant)
    {
        if (NplnNames.ResolveTenant(spelled, tenant) != tenant.ResourceName)
        {
            throw NplnContentException.InvalidArgument("the name is under another tenant");
        }
    }

    private static void RequirePath(string path)
    {
        var valid = path.Length is > 0 and <= MaxPathLength
            && path.IndexOf('\0') < 0
            && !path.StartsWith('/')
            && !path.EndsWith('/')
            && !path.Contains("//", StringComparison.Ordinal);
        if (!valid)
        {
            throw NplnContentException.InvalidArgument("bad document path");
        }
    }
}
