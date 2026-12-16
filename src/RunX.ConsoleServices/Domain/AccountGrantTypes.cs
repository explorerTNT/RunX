namespace RunX.ConsoleServices.Domain;

/// <summary>Значения поля <c>grant_type</c> обмена на токены сервера аккаунтов.</summary>
public static class AccountGrantTypes
{
    /// <summary>Обмен одноразового кода авторизации.</summary>
    public const string AuthorizationCode = "authorization_code";

    /// <summary>Обмен токена обновления.</summary>
    public const string RefreshToken = "refresh_token";

    /// <summary>Обмен токена сессии.</summary>
    public const string SessionToken = "urn:ietf:params:oauth:grant-type:jwt-bearer-session-token";

    /// <summary>Разбирает значение поля <c>grant_type</c>.</summary>
    /// <exception cref="FormatException">Значение не поддерживается.</exception>
    public static AccountTokenGrant Parse(string grantType) =>
        grantType switch
        {
            AuthorizationCode => AccountTokenGrant.AuthorizationCode,
            RefreshToken => AccountTokenGrant.RefreshToken,
            SessionToken => AccountTokenGrant.SessionToken,
            _ => throw new FormatException("Неподдерживаемый способ обмена."),
        };
}
