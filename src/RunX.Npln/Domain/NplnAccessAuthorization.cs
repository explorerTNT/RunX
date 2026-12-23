using System.Text.Json.Serialization;

namespace RunX.Npln.Domain;

/// <summary>Права из токена доступа: игре они нужны в полях токена, иначе она считает себя без прав.</summary>
public sealed record NplnAccessAuthorization(
    [property: JsonPropertyName("allow")] string[] Allow,
    [property: JsonPropertyName("deny")] string[] Deny,
    [property: JsonPropertyName("nso_restricted")] bool NsoRestricted);
