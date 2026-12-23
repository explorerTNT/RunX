using System.Text.Json;
using RunX.ConsoleServices.Ports;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Обмен на токены сервера аккаунтов (<c>POST /connect/1.0.0/api/token</c> и
/// <c>api/session_token</c>). Код авторизации расходуется за один обмен; токен
/// обновления и токен сессии обмениваются многократно, пока не истекли. Токен,
/// выданный настоящим сервером, подписи RunX не проходит и получает отказ
/// <c>invalid_grant</c>. Вместо кода авторизации принимается код привязки
/// консоли (<see cref="AccountLinkCodeService"/>): им консоль обменивается на токены
/// аккаунта. Аккаунт проверяется при каждом обмене: отключённый и удалённый аккаунт
/// токенов не получает.
/// </summary>
public sealed class AccountTokenService
{
    private readonly IAuthorizationCodeStore _codes;
    private readonly AccountLinkCodeService _linkCodes;
    private readonly AccountTokenIssuer _issuer;
    private readonly AccountTokenReader _reader;
    private readonly IAccountDirectory _accounts;
    private readonly IConsoleDigest _digest;
    private readonly TimeProvider _clock;

    /// <summary>Создаёт сценарий обмена токенами.</summary>
    public AccountTokenService(
        IAuthorizationCodeStore codes,
        AccountTokenIssuer issuer,
        AccountTokenReader reader,
        IAccountDirectory accounts,
        IConsoleDigest digest,
        AccountLinkCodeService linkCodes,
        TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(codes);
        ArgumentNullException.ThrowIfNull(issuer);
        ArgumentNullException.ThrowIfNull(linkCodes);
        _linkCodes = linkCodes;
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(digest);
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
        _codes = codes;
        _issuer = issuer;
        _reader = reader;
        _accounts = accounts;
        _digest = digest;
    }

    /// <summary>Обменивает код, токен обновления или токен сессии на набор токенов.</summary>
    /// <param name="grant">Способ обмена.</param>
    /// <param name="credential">Код авторизации, токен обновления или токен сессии.</param>
    /// <param name="redirectUri">Адрес возврата из запроса или null: сверяется с адресом кода.</param>
    /// <param name="scope">Права из запроса или null: тогда берутся права кода или стандартные.</param>
    public async Task<AccountTokenResult> ExchangeAsync(
        AccountTokenGrant grant,
        string credential,
        string? redirectUri,
        string? scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(credential);

        AccountTokenSubject subject;
        IssuedToken access;
        string sessionToken;
        string refreshToken;
        string effectiveScope;
        switch (grant)
        {
            case AccountTokenGrant.AuthorizationCode:
                var code = await _codes.TakeAsync(Hash(credential), cancellationToken);
                if (code is null)
                {
                    // Код привязки консоли: им консоль обменивается на токены напрямую, адрес
                    // возврата и верификатор PKCE к нему не привязаны.
                    if (await _linkCodes.ReadActiveAsync(credential, cancellationToken) is not { } linked)
                    {
                        return AccountTokenResult.Rejected();
                    }

                    sessionToken = _issuer.IssueSessionToken(linked).Token;
                    refreshToken = _issuer.IssueRefreshToken(linked).Token;
                    effectiveScope = scope ?? AccountAuthorizationRequest.DefaultScope;
                    subject = linked;
                    access = _issuer.IssueAccessToken(subject);
                    break;
                }

                if (redirectUri is not null && !string.Equals(redirectUri, code.RedirectUri, StringComparison.Ordinal))
                {
                    return AccountTokenResult.Rejected();
                }

                // Токен сессии мог быть выдан для кода заранее: консоль продолжает пользоваться им.
                sessionToken = code.SessionToken ?? _issuer.IssueSessionToken(code.Subject).Token;
                refreshToken = _issuer.IssueRefreshToken(code.Subject).Token;
                effectiveScope = code.Scope;
                subject = code.Subject;

                // Для гибридного ответа единого входа обмен возвращает тот же токен доступа,
                // к которому привязан выданный ранее идентификатор, пока тот не истёк.
                access = code.AccessToken is { } preissued && Remaining(preissued) is { } seconds
                    ? new IssuedToken(preissued, seconds)
                    : _issuer.IssueAccessToken(subject);
                break;
            case AccountTokenGrant.RefreshToken:
                if (Read(credential, AccountTokenIssuer.RefreshTokenType) is not { } refreshed)
                {
                    return AccountTokenResult.Rejected();
                }

                subject = refreshed;
                access = _issuer.IssueAccessToken(subject);
                refreshToken = credential;
                sessionToken = _issuer.IssueSessionToken(subject).Token;
                effectiveScope = scope ?? AccountAuthorizationRequest.DefaultScope;
                break;
            default:
                if (Read(credential, AccountTokenIssuer.SessionTokenType) is not { } session)
                {
                    return AccountTokenResult.Rejected();
                }

                subject = session;
                access = _issuer.IssueAccessToken(subject);
                sessionToken = credential;
                refreshToken = _issuer.IssueRefreshToken(subject).Token;
                effectiveScope = scope ?? AccountAuthorizationRequest.DefaultScope;
                break;
        }

        if (await _accounts.FindActiveAsync(subject.AccountId, cancellationToken) is null)
        {
            return AccountTokenResult.Rejected();
        }

        return AccountTokenResult.Success(
            new AccountTokenSet(subject, access, _issuer.IssueIdToken(subject, access.Token), refreshToken, sessionToken, effectiveScope));
    }

    // Оставшийся срок действия заранее выданного токена доступа или null, если он истёк.
    private long? Remaining(string accessToken)
    {
        try
        {
            var expiresAt = JsonWebToken.Parse(accessToken).Payload.GetProperty("exp").GetInt64();
            var seconds = expiresAt - _clock.GetUtcNow().ToUnixTimeSeconds();
            return seconds > 0 ? seconds : null;
        }
        catch (Exception exception) when (exception is FormatException or JsonException or InvalidOperationException or KeyNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// Выдаёт токен сессии для кода авторизации, не расходуя код: его консоль обменяет
    /// на токены следом. Повторный вызов возвращает тот же токен сессии. Код привязки
    /// консоли тоже обменивается на токен сессии, каждый раз новый. Идентификатор клиента
    /// из запроса, если он пригоден, становится аудиторией токенов кода привязки.
    /// </summary>
    public async Task<string?> ExchangeSessionTokenAsync(string code, string? clientId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);

        var hash = Hash(code);
        var stored = await _codes.FindAsync(hash, cancellationToken);
        if (stored is null)
        {
            var linked = await _linkCodes.ReadActiveAsync(code, cancellationToken);
            if (linked is null)
            {
                return null;
            }

            if (AccountLinkCodeService.NormalizeClientId(clientId) is { } requested)
            {
                linked = linked with { ClientId = requested };
            }

            return _issuer.IssueSessionToken(linked).Token;
        }

        if (stored.SessionToken is null)
        {
            stored = stored.WithSessionToken(_issuer.IssueSessionToken(stored.Subject).Token);
            await _codes.SaveAsync(stored, cancellationToken);
        }

        return stored.SessionToken;
    }

    private string Hash(string code) => Convert.ToHexStringLower(_digest.Sha256(System.Text.Encoding.UTF8.GetBytes(code)));

    private AccountTokenSubject? Read(string token, string type)
    {
        try
        {
            return _reader.ReadVerified(token, type);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
