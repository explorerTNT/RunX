using System.Text.Json.Serialization;

namespace RunX.ConsoleServices.Domain;

/// <summary>Тело ошибки сервера аккаунтов в формате OAuth 2.0.</summary>
/// <param name="Error">Код ошибки.</param>
/// <param name="Description">Пояснение.</param>
public sealed record AccountOAuthError(
    [property: JsonPropertyName("error")] string Error,
    [property: JsonPropertyName("error_description")] string Description)
{
    /// <summary>Код, токен или аккаунт неизвестны, израсходованы или недоступны (400).</summary>
    public const string InvalidGrant = "invalid_grant";

    /// <summary>Запрос не соответствует схеме (400).</summary>
    public const string InvalidRequest = "invalid_request";

    /// <summary>Способ обмена не поддерживается (400).</summary>
    public const string UnsupportedGrantType = "unsupported_grant_type";

    /// <summary>Токен доступа недействителен (401).</summary>
    public const string InvalidToken = "invalid_token";

    /// <summary>Запрос авторизации отклонён (400).</summary>
    public const string AccessDenied = "access_denied";

    /// <summary>Внутренняя ошибка сервера (500).</summary>
    public const string ServerError = "server_error";

    private const string GrantDescription = "The provided grant is invalid, expired, revoked, or does not match.";
    private const string BearerDescription = "The access token is invalid.";
    private const string DeniedDescription = "The authorization request is invalid.";

    /// <summary>Ошибка обмена: код или токен недействителен.</summary>
    public static AccountOAuthError Grant() => new(InvalidGrant, GrantDescription);

    /// <summary>Ошибка обмена: запрос не соответствует схеме.</summary>
    public static AccountOAuthError Request() => new(InvalidRequest, "The request is missing a required parameter or is otherwise malformed.");

    /// <summary>Ошибка обмена: способ обмена не поддерживается.</summary>
    public static AccountOAuthError UnsupportedGrant() => new(UnsupportedGrantType, "The grant type is not supported.");

    /// <summary>Ошибка доступа: токен недействителен.</summary>
    public static AccountOAuthError Token() => new(InvalidToken, BearerDescription);

    /// <summary>Ошибка запроса авторизации.</summary>
    public static AccountOAuthError Denied() => new(AccessDenied, DeniedDescription);
}
