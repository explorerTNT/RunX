using System.Text.Json.Serialization;

namespace RunX.Npln.Domain.Sessions;

/// <summary>Блок gamesync токена сессии: комната, сессия пользователя, команда и атрибуты игрока.</summary>
public sealed record NplnGamesyncClaims
{
    [JsonPropertyName("attr")]
    public string Attributes { get; init; } = string.Empty;

    [JsonPropertyName("gsid")]
    public string GameSessionId { get; init; } = string.Empty;

    [JsonPropertyName("ltcy")]
    public string Latencies { get; init; } = string.Empty;

    [JsonPropertyName("team")]
    public string Team { get; init; } = string.Empty;

    [JsonPropertyName("tid")]
    public string TenantId { get; init; } = string.Empty;

    [JsonPropertyName("typ")]
    public int Kind { get; init; }

    [JsonPropertyName("uid")]
    public string UserName { get; init; } = string.Empty;

    [JsonPropertyName("usid")]
    public string UserSessionId { get; init; } = string.Empty;
}
