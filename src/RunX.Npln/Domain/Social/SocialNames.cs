namespace RunX.Npln.Domain;

/// <summary>
/// Имена ресурсов социальных служб NPLN. Игра разбирает каждое имя ресурса и аварийно завершается
/// (2162-0001), если имя не разобралось, поэтому все имена собираются здесь одной формой.
/// </summary>
public static class SocialNames
{
    /// <summary>Имя ресурса игрока: tenants/{t}/users/{u}.</summary>
    public static string User(string tenantResourceName, string userName) => tenantResourceName + "/users/" + userName;

    /// <summary>Имя ресурса присутствия игрока: tenants/{t}/users/{u}/presence.</summary>
    public static string Presence(string tenantResourceName, string userName) => User(tenantResourceName, userName) + "/presence";

    /// <summary>Имя игрока из имени ресурса присутствия.</summary>
    public static string UserOfPresence(string presenceName)
    {
        var user = presenceName.EndsWith("/presence", StringComparison.Ordinal) ? presenceName[..^"/presence".Length] : presenceName;
        return NplnNames.LastSegment(user);
    }

    /// <summary>Запись о друге в списке игрока: tenants/{t}/users/{u}/friendUsers/{f}.</summary>
    public static string FriendUser(string tenantResourceName, string userName, string friendUserName) =>
        User(tenantResourceName, userName) + "/friendUsers/" + friendUserName;

    /// <summary>Запись о заблокированном игроке в списке игрока: tenants/{t}/users/{u}/blockingUsers/{b}.</summary>
    public static string BlockingUser(string tenantResourceName, string userName, string blockedUserName) =>
        User(tenantResourceName, userName) + "/blockingUsers/" + blockedUserName;
}
