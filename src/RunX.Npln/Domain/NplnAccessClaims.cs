using System.Text.Json.Serialization;

namespace RunX.Npln.Domain;

/// <summary>Заявки блока npln токена доступа. Состав и порядок полей сняты с настоящего ответа.</summary>
public sealed record NplnAccessClaims(
    [property: JsonPropertyName("aid")] string AccountId,
    [property: JsonPropertyName("app_id")] string ApplicationId,
    [property: JsonPropertyName("authorization")] NplnAccessAuthorization Authorization,
    [property: JsonPropertyName("ext_id")] string ExternalId,
    [property: JsonPropertyName("ext_id_type")] int ExternalIdType,
    [property: JsonPropertyName("tid")] string TenantId);
