using System.Text.Json;
using System.Text.Json.Serialization;

namespace RunX.Npln.Domain;

/// <summary>
/// Заявки токена доступа NPLN. Игра читает из них свои права: токен, который ей не разобрать,
/// означает «без прав», и она объявляет себя офлайн, хотя все вызовы отвечают успехом.
/// </summary>
public sealed record NplnAccessToken(
    [property: JsonPropertyName("exp")] long ExpiresAtUnixSeconds,
    [property: JsonPropertyName("iat")] long IssuedAtUnixSeconds,
    [property: JsonPropertyName("iss")] string Issuer,
    [property: JsonPropertyName("sub")] string Subject,
    [property: JsonPropertyName("npln")] NplnAccessClaims Claims)
{
    public const string Algorithm = "ES256";
    public const string Jku = "jwkSets/nplnAccessToken";
    public const string DefaultIssuer = "default iss";

    /// <summary>Выдаёт заявки для игрока на заданный срок.</summary>
    public static NplnAccessToken Issue(DateTimeOffset now, TimeSpan lifetime, NplnPlayer player, NplnTenant tenant) => new(
        now.Add(lifetime).ToUnixTimeSeconds(),
        now.ToUnixTimeSeconds(),
        DefaultIssuer,
        player.UserName,
        new NplnAccessClaims(
            NplnNames.AccountId(player.UserName),
            tenant.ApplicationId,
            new NplnAccessAuthorization(["**"], [], false),
            player.ExternalId,
            1,
            tenant.Id));

    public string ToClaimsJson() => JsonSerializer.Serialize(this);

    /// <summary>Разбирает заявки. Возвращает null, если текст не заявки токена.</summary>
    public static NplnAccessToken? FromClaimsJson(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<NplnAccessToken>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
