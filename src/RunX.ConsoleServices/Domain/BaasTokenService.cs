using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Токены сервера аккаунтов консоли (BaaS): анонимный токен (доступ службы без
/// пользователя), токен пользователя и идентификатор пользователя. Все три подписаны
/// RS256 ключом модуля под идентификатором издателя BaaS, срок действия три часа.
/// Сведения о консоли синтетические, как в токенах dauth.
/// </summary>
public sealed class BaasTokenService
{
    /// <summary>Издатель токенов BaaS.</summary>
    public const string Issuer = "https://m-lp1.baas.nintendo.com";

    /// <summary>Адрес набора ключей, по которому консоль проверяет подпись токенов BaaS.</summary>
    public const string KeysUrl = "https://m-lp1.baas.nintendo.com/1.0.0/certificates";

    /// <summary>Публичный идентификатор клиента BaaS из открытой документации: поля <c>sub</c> и <c>aud</c>.</summary>
    public const string ClientId = "ed9e2f05d286f7b8";

    /// <summary>Срок действия токенов в секундах: три часа, как у настоящего сервера.</summary>
    public const long TokenLifetimeSeconds = 10800;

    /// <summary>Тип токена доступа.</summary>
    public const string TokenType = "token";

    /// <summary>Тип идентификатора пользователя.</summary>
    public const string IdTokenType = "id_token";

    /// <summary>Значение <c>bs:grt</c> анонимного токена.</summary>
    public const int AnonymousGrantType = 1;

    /// <summary>Значение <c>bs:grt</c> токена пользователя.</summary>
    public const int UserGrantType = 2;

    // Коды состояния из открытой документации по токенам BaaS.
    private static readonly long[] AnonymousStatus = [385];
    private static readonly long[] UserStatus = [10414578180576298, 272640, 1, 0, 0, 19316357715722240, 16];

    private readonly JwtWriter _writer;
    private readonly ConsoleIssuerKeys _keys;
    private readonly IConsoleRandom _random;
    private readonly TimeProvider _clock;

    /// <summary>Создаёт службу токенов BaaS.</summary>
    public BaasTokenService(JwtWriter writer, ConsoleIssuerKeys keys, IConsoleRandom random, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(clock);
        _writer = writer;
        _keys = keys;
        _random = random;
        _clock = clock;
    }

    /// <summary>Выдаёт анонимный токен: доступ к службе от имени консоли без пользователя.</summary>
    public IssuedToken IssueAnonymous()
    {
        var (issuedAt, expiresAt) = Lifetime();
        var claims = new BaasAnonymousTokenClaims(
            ClientId,
            ClientId,
            AnonymousStatus,
            new BaasTokenDevice(ConsoleIdentity.DeviceType, ConsoleIdentity.ProductCode, ConsoleIdentity.Subject, ConsoleIdentity.SerialNumber, false),
            Issuer,
            TokenType,
            AnonymousGrantType,
            expiresAt,
            issuedAt,
            TokenIdentifier.New(_random));
        return new IssuedToken(_writer.Write(KeysUrl, _keys.BaasKid, claims).Compact, TokenLifetimeSeconds);
    }

    /// <summary>Выдаёт токен пользователя BaaS.</summary>
    /// <param name="userId">Идентификатор пользователя консоли: 16 шестнадцатеричных цифр.</param>
    /// <param name="deviceAccountId">Аккаунт устройства, под которым выполнен вход.</param>
    public IssuedToken IssueUserToken(string userId, string deviceAccountId)
    {
        ArgumentException.ThrowIfNullOrEmpty(userId);
        ArgumentException.ThrowIfNullOrEmpty(deviceAccountId);

        var (issuedAt, expiresAt) = Lifetime();
        var claims = new BaasUserTokenClaims(
            userId,
            ClientId,
            expiresAt,
            issuedAt,
            Issuer,
            TokenIdentifier.New(_random),
            TokenType,
            UserGrantType,
            deviceAccountId,
            UserStatus);
        return new IssuedToken(_writer.Write(KeysUrl, _keys.BaasKid, claims).Compact, TokenLifetimeSeconds);
    }

    /// <summary>Выдаёт идентификатор пользователя, который консоль передаёт игровым серверам.</summary>
    /// <param name="userId">Идентификатор пользователя консоли.</param>
    /// <param name="deviceAccountId">Аккаунт устройства, под которым выполнен вход.</param>
    /// <param name="application">Сведения о приложении из токена приложения или null без него.</param>
    public IssuedToken IssueIdToken(string userId, string deviceAccountId, BaasApplicationClaims? application)
    {
        ArgumentException.ThrowIfNullOrEmpty(userId);
        ArgumentException.ThrowIfNullOrEmpty(deviceAccountId);

        var (issuedAt, expiresAt) = Lifetime();
        var claims = new BaasIdTokenClaims(
            userId,
            ClientId,
            expiresAt,
            issuedAt,
            Issuer,
            TokenIdentifier.New(_random),
            IdTokenType,
            deviceAccountId,
            application);
        return new IssuedToken(_writer.Write(KeysUrl, _keys.BaasKid, claims).Compact, TokenLifetimeSeconds);
    }

    private (long IssuedAt, long ExpiresAt) Lifetime()
    {
        var issuedAt = _clock.GetUtcNow().ToUnixTimeSeconds();
        return (issuedAt, issuedAt + TokenLifetimeSeconds);
    }
}
