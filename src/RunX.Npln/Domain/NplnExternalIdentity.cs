using System.Text.Json;
using RunX.ConsoleServices.Domain;

namespace RunX.Npln.Domain;

/// <summary>Тождество, которое игра предъявляет при входе: токен профиля консоли от сервера аккаунтов RunX.</summary>
public sealed record NplnExternalIdentity(string ExternalId, string ApplicationId, DateTimeOffset ExpiresAt)
{
    /// <summary>Разбирает заявки токена без проверки подписи. null, если это не токен профиля консоли.</summary>
    public static NplnExternalIdentity? FromPayload(JsonElement payload)
    {
        try
        {
            if (payload.ValueKind != JsonValueKind.Object
                || !payload.TryGetProperty("sub", out var subject)
                || !payload.TryGetProperty("exp", out var expires)
                || !payload.TryGetProperty("nintendo", out var application)
                || !application.TryGetProperty("ai", out var applicationId)
                || subject.ValueKind != JsonValueKind.String
                || applicationId.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            return new NplnExternalIdentity(subject.GetString()!, applicationId.GetString()!, DateTimeOffset.FromUnixTimeSeconds(expires.GetInt64()));
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
