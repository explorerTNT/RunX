namespace RunX.ConsoleServices.Domain;

/// <summary>Способ обмена на токены сервера аккаунтов: значение поля <c>grant_type</c>.</summary>
public enum AccountTokenGrant
{
    /// <summary>Одноразовый код авторизации с адреса возврата (<c>authorization_code</c>).</summary>
    AuthorizationCode = 0,

    /// <summary>Токен обновления (<c>refresh_token</c>).</summary>
    RefreshToken = 1,

    /// <summary>Токен сессии (<c>urn:ietf:params:oauth:grant-type:jwt-bearer-session-token</c>).</summary>
    SessionToken = 2,
}
