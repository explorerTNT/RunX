using System.Buffers.Text;
using System.Text;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Токены сервера аккаунтов (Accounts): токен доступа и идентификатор на 15 минут,
/// токен обновления и токен сессии на долгий срок. Все подписаны RS256 ключом модуля
/// под идентификатором издателя Accounts. Состав полей как у настоящих токенов.
/// </summary>
public sealed class AccountTokenIssuer
{
    /// <summary>Издатель токенов.</summary>
    public const string Issuer = "https://accounts.nintendo.com";

    /// <summary>Адрес набора ключей, по которому консоль проверяет подпись токенов.</summary>
    public const string KeysUrl = "https://accounts.nintendo.com/1.0.0/certificates";

    /// <summary>Тип токена доступа.</summary>
    public const string TokenType = "token";

    /// <summary>Тип токена-идентификатора.</summary>
    public const string IdTokenType = "id_token";

    /// <summary>Тип токена обновления.</summary>
    public const string RefreshTokenType = "na_refresh";

    /// <summary>Тип токена сессии.</summary>
    public const string SessionTokenType = "session_token";

    /// <summary>Срок действия токена доступа и идентификатора в секундах.</summary>
    public const long AccessTokenLifetimeSeconds = 900;

    /// <summary>Срок действия токена обновления и токена сессии.</summary>
    public static readonly TimeSpan CredentialLifetime = TimeSpan.FromDays(365);

    /// <summary>Код способа выдачи в поле <c>ac:grt</c>.</summary>
    public const int GrantType = 1;

    /// <summary>Коды прав в поле <c>ac:scp</c>.</summary>
    public static readonly IReadOnlyList<int> ScopeCodes = [1];

    private readonly JwtWriter _writer;
    private readonly ConsoleIssuerKeys _keys;
    private readonly IConsoleRandom _random;
    private readonly IConsoleDigest _digest;
    private readonly TimeProvider _clock;

    /// <summary>Создаёт выдачу токенов Accounts.</summary>
    public AccountTokenIssuer(
        JwtWriter writer,
        ConsoleIssuerKeys keys,
        IConsoleRandom random,
        IConsoleDigest digest,
        TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(digest);
        ArgumentNullException.ThrowIfNull(clock);
        _writer = writer;
        _keys = keys;
        _random = random;
        _digest = digest;
        _clock = clock;
    }

    /// <summary>Выдаёт токен доступа.</summary>
    public IssuedToken IssueAccessToken(AccountTokenSubject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var (issuedAt, expiresAt) = Lifetime(AccessTokenLifetimeSeconds);
        var claims = new AccountAccessTokenClaims(
            Issuer, subject.NintendoAccountId, subject.ClientId, expiresAt, issuedAt, TokenIdentifier.New(_random),
            TokenType, GrantType, ScopeCodes, subject.AccountIdHex);
        return new IssuedToken(_writer.Write(KeysUrl, _keys.AccountsKid, claims).Compact, AccessTokenLifetimeSeconds);
    }

    /// <summary>Выдаёт идентификатор аккаунта, привязанный к токену доступа и, если задан, к коду авторизации.</summary>
    /// <param name="subject">Субъект токена.</param>
    /// <param name="accessToken">Токен доступа, выданный вместе с идентификатором.</param>
    /// <param name="codeValue">Значение кода авторизации гибридного ответа или null.</param>
    public IssuedToken IssueIdToken(AccountTokenSubject subject, string accessToken, string? codeValue = null)
    {
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);
        if (codeValue is not null)
        {
            ArgumentException.ThrowIfNullOrEmpty(codeValue);
        }

        var (issuedAt, expiresAt) = Lifetime(AccessTokenLifetimeSeconds);
        var claims = new AccountIdTokenClaims(
            Issuer,
            subject.NintendoAccountId,
            subject.ClientId,
            expiresAt,
            issuedAt,
            TokenIdentifier.New(_random),
            subject.Nonce,
            Base64Url.EncodeToString(_digest.Sha256(Encoding.ASCII.GetBytes(accessToken)).AsSpan(0, 16)),
            IdTokenType,
            ConsoleProfile.Country,
            subject.AccountIdHex,
            // Гибридный ответ: идентификатор связывается и с кодом, половиной хеша его значения.
            codeValue is null ? null : Base64Url.EncodeToString(_digest.Sha256(Encoding.ASCII.GetBytes(codeValue)).AsSpan(0, 16)));
        return new IssuedToken(_writer.Write(KeysUrl, _keys.AccountsKid, claims).Compact, AccessTokenLifetimeSeconds);
    }

    /// <summary>Выдаёт токен обновления.</summary>
    public IssuedToken IssueRefreshToken(AccountTokenSubject subject) => IssueCredential(subject, RefreshTokenType);

    /// <summary>Выдаёт токен сессии.</summary>
    public IssuedToken IssueSessionToken(AccountTokenSubject subject) => IssueCredential(subject, SessionTokenType);

    private IssuedToken IssueCredential(AccountTokenSubject subject, string type)
    {
        var (issuedAt, expiresAt) = Lifetime((long)CredentialLifetime.TotalSeconds);
        var claims = new AccountCredentialClaims(
            Issuer, subject.NintendoAccountId, subject.ClientId, expiresAt, issuedAt, TokenIdentifier.New(_random), type, subject.Nonce, subject.AccountIdHex);
        return new IssuedToken(_writer.Write(claims).Compact, (long)CredentialLifetime.TotalSeconds);
    }

    private (long IssuedAt, long ExpiresAt) Lifetime(long seconds)
    {
        var issuedAt = _clock.GetUtcNow().ToUnixTimeSeconds();
        return (issuedAt, issuedAt + seconds);
    }
}
