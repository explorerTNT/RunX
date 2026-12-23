namespace RunX.Npln.Domain;

/// <summary>Вызов NPLN: в каком тенанте он сделан и кем. Внешний идентификатор в журнал не пишется.</summary>
public sealed record NplnCall(string TenantResourceName, string? UserName, string? ExternalId, string TraceId)
{
    /// <summary>Значит, что токен доступа проверен и принадлежит игроку.</summary>
    public bool IsAuthenticated => UserName is not null && ExternalId is not null;

    /// <summary>Имя ресурса игрока: тенант вызова и идентификатор из токена.</summary>
    public string UserResourceName => TenantResourceName + "/users/" + UserName;
}
