using RunX.Identity.Domain;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Одноразовый код авторизации сервера аккаунтов: выдаётся страницей входа после входа
/// или регистрации и обменивается на токены один раз. Код привязан к состоянию, адресу
/// возврата и клиенту из запроса авторизации, срок десять минут. Хранится в виде хеша.
/// </summary>
public sealed record AuthorizationCode
{
    /// <summary>Срок действия кода.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    /// <summary>Создаёт код авторизации.</summary>
    /// <param name="codeHash">Хеш значения кода: по нему код ищется в хранилище.</param>
    /// <param name="subject">Аккаунт, для которого выдан код.</param>
    /// <param name="state">Значение <c>state</c> из запроса авторизации.</param>
    /// <param name="redirectUri">Адрес возврата из запроса авторизации.</param>
    /// <param name="scope">Права из запроса авторизации.</param>
    /// <param name="sessionState">Значение <c>session_state</c> для адреса возврата.</param>
    /// <param name="createdAt">Время выдачи в UTC.</param>
    /// <param name="expiresAt">Срок действия в UTC.</param>
    /// <param name="sessionToken">Токен сессии, выданный для кода заранее, или null.</param>
    /// <param name="accessToken">Токен доступа, выданный для кода заранее (гибридный ответ), или null.</param>
    public AuthorizationCode(
        string codeHash,
        AccountTokenSubject subject,
        string state,
        string redirectUri,
        string scope,
        string sessionState,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt,
        string? sessionToken,
        string? accessToken = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(codeHash);
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrEmpty(redirectUri);
        ArgumentException.ThrowIfNullOrEmpty(scope);
        ArgumentException.ThrowIfNullOrEmpty(sessionState);

        CodeHash = codeHash;
        Subject = subject;
        State = state;
        RedirectUri = redirectUri;
        Scope = scope;
        SessionState = sessionState;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
        SessionToken = sessionToken;
        AccessToken = accessToken;
    }

    /// <summary>Хеш значения кода: по нему код ищется в хранилище.</summary>
    public string CodeHash { get; }

    /// <summary>Аккаунт, для которого выдан код.</summary>
    public AccountTokenSubject Subject { get; }

    /// <summary>Значение <c>state</c> из запроса авторизации.</summary>
    public string State { get; }

    /// <summary>Адрес возврата из запроса авторизации.</summary>
    public string RedirectUri { get; }

    /// <summary>Права из запроса авторизации.</summary>
    public string Scope { get; }

    /// <summary>Значение <c>session_state</c> для адреса возврата.</summary>
    public string SessionState { get; }

    /// <summary>Время выдачи в UTC.</summary>
    public DateTimeOffset CreatedAt { get; }

    /// <summary>Срок действия в UTC. Код недействителен начиная с этого момента.</summary>
    public DateTimeOffset ExpiresAt { get; }

    /// <summary>Токен сессии, выданный для кода заранее, или null.</summary>
    public string? SessionToken { get; }

    /// <summary>
    /// Токен доступа, выданный для кода заранее, или null. В гибридном ответе единого входа
    /// идентификатор аккаунта связан с ним полем <c>at_hash</c>, поэтому обмен кода возвращает тот же токен.
    /// </summary>
    public string? AccessToken { get; }

    /// <summary>Срок действия истёк к моменту <paramref name="now"/>.</summary>
    public bool IsExpiredAt(DateTimeOffset now) => now >= ExpiresAt;

    /// <summary>Возвращает код с заранее выданным токеном сессии.</summary>
    public AuthorizationCode WithSessionToken(string sessionToken) =>
        new(CodeHash, Subject, State, RedirectUri, Scope, SessionState, CreatedAt, ExpiresAt, sessionToken, AccessToken);

    /// <summary>Возвращает код с заранее выданным токеном доступа.</summary>
    public AuthorizationCode WithAccessToken(string accessToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(accessToken);
        return new AuthorizationCode(CodeHash, Subject, State, RedirectUri, Scope, SessionState, CreatedAt, ExpiresAt, SessionToken, accessToken);
    }

    /// <summary>Не выводит значение кода и токен сессии.</summary>
    public override string ToString() => $"AuthorizationCode {{ ExpiresAt = {ExpiresAt:O} }}";
}
