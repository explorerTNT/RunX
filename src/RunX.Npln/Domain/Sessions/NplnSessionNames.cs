namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Имена ресурсов комнат, подбора и подключения. Игра разбирает каждое полученное имя и
/// аварийно завершается (2162-0001), если имя не разобралось, поэтому имена собираются только здесь
/// и всегда под настоящим тенантом: псевдоним tenants/current в ответах не встречается.
/// </summary>
public static class NplnSessionNames
{
    public const string GameSessions = "gameSessions";
    public const string UserSessions = "userSessions";
    public const string CreationTickets = "gameSessionCreationTickets";
    public const string MatchmakingTickets = "matchmakingTickets";
    public const string MatchmakingConfigs = "matchmakingConfigs";
    public const string IceServerSets = "iceServerSets";
    public const string LatencyServers = "latencyMeasurementServers";

    /// <summary>Коллекция кодов комнат в написании, которое SDK сравнивает побайтно: с большой буквы.</summary>
    public const string ShortAliases = "GameSessionShortAliases";

    public const string Acceptances = "acceptances";

    /// <summary>Новый идентификатор ресурса: UUID версии 4, как в ответах настоящей службы.</summary>
    public static string NewId() => Guid.NewGuid().ToString("D");

    public static string GameSession(string tenant, string id) => tenant + "/" + GameSessions + "/" + id;

    public static string UserSession(string gameSession, string id) => gameSession + "/" + UserSessions + "/" + id;

    public static string CreationTicket(string tenant, string id) => tenant + "/" + CreationTickets + "/" + id;

    public static string MatchmakingTicket(string tenant, string id) => tenant + "/" + MatchmakingTickets + "/" + id;

    public static string MatchmakingConfig(string tenant, string name) => tenant + "/" + MatchmakingConfigs + "/" + name;

    public static string IceServerSet(string tenant, string name) => tenant + "/" + IceServerSets + "/" + name;

    public static string LatencyServer(string tenant, string suffix) => tenant + "/" + LatencyServers + "/" + suffix;

    public static string ShortAlias(string tenant, string code) => tenant + "/" + ShortAliases + "/" + code;

    public static string Acceptance(string tenant, string id) => tenant + "/" + Acceptances + "/" + id;

    public static string User(string tenant, string userName) => tenant + "/users/" + userName;

    /// <summary>
    /// Идентификатор в имени ресурса заданной коллекции. Голый идентификатор тоже принимается.
    /// null, если имя пустое или принадлежит другой коллекции.
    /// </summary>
    public static string? IdIn(string? resource, string collection)
    {
        if (string.IsNullOrWhiteSpace(resource))
        {
            return null;
        }

        var segments = resource.Split('/');
        for (var index = 0; index < segments.Length - 1; index++)
        {
            if (segments[index] == collection)
            {
                return segments[index + 1];
            }
        }

        return segments.Length == 1 ? segments[0] : null;
    }

    /// <summary>Имя пользователя из ресурса users/{u}. Пусто для users/current и пустого имени.</summary>
    public static string UserOf(string? user)
    {
        var id = NplnNames.LastSegment(user ?? string.Empty);
        return id.Length == 0 || id == "current" ? string.Empty : id;
    }
}
