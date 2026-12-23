namespace RunX.Npln.Domain;

/// <summary>
/// Тенант NPLN: слот одной игры на сервере. Splatoon 3 обращается к единственному тенанту,
/// и его идентификатор известен из открытой документации по протоколу.
/// </summary>
public sealed record NplnTenant(string Id, string ApplicationId)
{
    public static readonly NplnTenant Splatoon3 = new("t-dce9377b-lp1", "0100c2500fc20000");

    /// <summary>Имя ресурса тенанта в том виде, в каком игра пишет его в запросах.</summary>
    public string ResourceName => "tenants/" + Id;
}
