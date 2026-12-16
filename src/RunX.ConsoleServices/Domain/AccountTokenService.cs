using RunX.ConsoleServices.Ports;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Обмен на токены сервера аккаунтов (<c>POST /connect/1.0.0/api/token</c> и
/// <c>api/session_token</c>). Код авторизации расходуется за один обмен; токен
/// обновления и токен сессии обмениваются многократно, пока не истекли. Токен,
/// выданный настоящим сервером, подписи RunX не проходит и получает отказ
/// <c>invalid_grant</c>. Аккаунт проверяется при каждом обмене: отключённый
/// и удалённый аккаунт токенов не получает.
/// </summary>
public sealed class AccountTokenService
{
    private readonly IAuthorizationCodeStore _codes;
    private readonly AccountTokenIssuer _issuer;
    private readonly AccountTokenReader _reader;
    private readonly IAccountDirectory _accounts;
    private readonly IConsoleDigest _digest;

    /// <summary>Создаёт сценарий обмена токенами.</summary>
    public AccountTokenService(
        IAuthorizationCodeStore codes,
        AccountTokenIssuer issuer,
        AccountTokenReader reader,
        IAccountDirectory accounts,
        IConsoleDigest digest)
    {
        ArgumentNullException.ThrowIfNull(codes);
        ArgumentNullException.ThrowIfNull(issuer);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(digest);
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
        string sessionToken;
        string refreshToken;
        string effectiveScope;
        switch (grant)
        {
            case AccountTokenGrant.AuthorizationCode:
                var code = await _codes.TakeAsync(Hash(credential), cancellationToken);
                if (code is null || (redirectUri is not null && !string.Equals(redirectUri, code.RedirectUri, StringComparison.Ordinal)))
                {
                    return AccountTokenResult.Rejected();
                }

                // Токен сессии мог быть выдан для кода заранее: консоль продолжает пользоваться им.
                sessionToken = code.SessionToken ?? _issuer.IssueSessionToken(code.Subject).Token;
                refreshToken = _issuer.IssueRefreshToken(code.Subject).Token;
                effectiveScope = code.Scope;
                subject = code.Subject;
                break;
            case AccountTokenGrant.RefreshToken:
                if (Read(credential, AccountTokenIssuer.RefreshTokenType) is not { } refreshed)
                {
                    return AccountTokenResult.Rejected();
                }

                subject = refreshed;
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
                sessionToken = credential;
                refreshToken = _issuer.IssueRefreshToken(subject).Token;
                effectiveScope = scope ?? AccountAuthorizationRequest.DefaultScope;
                break;
        }

        if (await _accounts.FindActiveAsync(subject.AccountId, cancellationToken) is null)
        {
            return AccountTokenResult.Rejected();
        }

        var access = _issuer.IssueAccessToken(subject);
        return AccountTokenResult.Success(
            new AccountTokenSet(subject, access, _issuer.IssueIdToken(subject, access.Token), refreshToken, sessionToken, effectiveScope));
    }

    /// <summary>
    /// Выдаёт токен сессии для кода авторизации, не расходуя код: его консоль обменяет
    /// на токены следом. Повторный вызов возвращает тот же токен сессии.
    /// </summary>
    public async Task<string?> ExchangeSessionTokenAsync(string code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);

        var hash = Hash(code);
        var stored = await _codes.FindAsync(hash, cancellationToken);
        if (stored is null)
        {
            return null;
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
