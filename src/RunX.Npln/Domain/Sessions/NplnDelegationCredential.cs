using System.Text.Json;
using System.Text.Json.Serialization;
using Nn.Npln.Matchmaking.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Заявки токена делегирования: игрок sub разрешил игроку man действовать за себя в тенанте tid
/// с перечисленными действиями. Токен живёт минуты: его хватает на один подбор.
/// </summary>
public sealed record NplnDelegationCredential(
    [property: JsonPropertyName("exp")] long ExpiresAtUnixSeconds,
    [property: JsonPropertyName("iat")] long IssuedAtUnixSeconds,
    [property: JsonPropertyName("iss")] string Issuer,
    [property: JsonPropertyName("sub")] string Delegator,
    [property: JsonPropertyName("man")] string Mandatary,
    [property: JsonPropertyName("tid")] string TenantId,
    [property: JsonPropertyName("act")] int[] Actions)
{
    public const string IssuerName = "npln-delegation";

    public IReadOnlyList<DelegationAction> Grants => Actions.Select(action => (DelegationAction)action).ToArray();

    public static NplnDelegationCredential Issue(
        DateTimeOffset now,
        TimeSpan lifetime,
        string delegator,
        string mandatary,
        string tenantId,
        IEnumerable<DelegationAction> actions) => new(
        now.Add(lifetime).ToUnixTimeSeconds(),
        now.ToUnixTimeSeconds(),
        IssuerName,
        delegator,
        mandatary,
        tenantId,
        actions.Select(action => (int)action).ToArray());

    public bool IsLiveAt(DateTimeOffset now) => ExpiresAtUnixSeconds > now.ToUnixTimeSeconds();

    public string ToJson() => JsonSerializer.Serialize(this);

    /// <summary>Разбирает заявки. null, если текст не заявки токена делегирования.</summary>
    public static NplnDelegationCredential? FromJson(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<NplnDelegationCredential>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
