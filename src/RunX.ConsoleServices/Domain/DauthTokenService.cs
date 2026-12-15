using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Токены dauth: токен устройства (JWT RS256 на сутки) и edge-токен. Токен устройства консоль
/// предъявляет aauth и другим службам; в его полезной нагрузке идентификатор клиента из запроса
/// и синтетические значения консоли. Значения запроса в журнал не пишутся.
/// </summary>
public sealed class DauthTokenService
{
    /// <summary>Издатель токенов устройства.</summary>
    public const string Issuer = "dauth-lp1.ndas.srv.nintendo.net";

    /// <summary>Адрес набора ключей для проверки токенов устройства.</summary>
    public const string KeysUrl = "https://dcert-lp1.ndas.srv.nintendo.net/keys";

    /// <summary>Срок действия токенов в секундах: сутки, как у настоящего сервера.</summary>
    public const long TokenLifetimeSeconds = 86400;

    private const int EdgeTokenHmacBytes = 32;

    private readonly JwtWriter _writer;
    private readonly IConsoleRandom _random;
    private readonly TimeProvider _clock;

    /// <summary>Создаёт службу токенов dauth.</summary>
    public DauthTokenService(JwtWriter writer, IConsoleRandom random, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(clock);
        _writer = writer;
        _random = random;
        _clock = clock;
    }

    /// <summary>Выдаёт токен устройства для идентификатора клиента из запроса.</summary>
    /// <param name="clientId">Идентификатор клиента: попадает в поле <c>aud</c>.</param>
    /// <param name="ist">Признак <c>ist</c> из запроса.</param>
    public IssuedToken IssueDeviceToken(string clientId, bool ist)
    {
        ArgumentException.ThrowIfNullOrEmpty(clientId);

        var issuedAt = _clock.GetUtcNow().ToUnixTimeSeconds();
        var claims = new DeviceTokenClaims(
            ConsoleIdentity.Subject,
            Issuer,
            clientId,
            issuedAt + TokenLifetimeSeconds,
            issuedAt,
            TokenIdentifier.New(_random),
            new DeviceTokenNintendo(ConsoleIdentity.SerialNumber, ConsoleIdentity.ProductCode, ConsoleIdentity.DeviceType, ist));
        return new IssuedToken(_writer.Write(KeysUrl, claims).Compact, TokenLifetimeSeconds);
    }

    /// <summary>
    /// Выдаёт edge-токен: произвольную строку в форме настоящего значения (срок, субъект
    /// и случайные значения). Настоящий edge-токен подписан ключом сети доставки содержимого,
    /// которого у RunX нет, а само содержимое RunX не раздаёт, поэтому проверить такой токен некому.
    /// </summary>
    public IssuedToken IssueEdgeToken()
    {
        var expiresAt = _clock.GetUtcNow().ToUnixTimeSeconds() + TokenLifetimeSeconds;
        var token = $"exp={expiresAt}~acl=/*~data=sub={ConsoleIdentity.Subject}.sn={ConsoleIdentity.SerialNumber}.id={TokenIdentifier.New(_random)}"
            + $"~hmac={Convert.ToHexStringLower(_random.NextBytes(EdgeTokenHmacBytes))}";
        return new IssuedToken(token, TokenLifetimeSeconds);
    }
}
