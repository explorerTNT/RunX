using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Токены aauth: токен приложения (JWT RS256 на сутки), который требуется игре для доступа
/// к серверам NEX и NPLN. Политика онлайн-игры всегда <c>FREE</c>: подписка не требуется,
/// поэтому поле <c>ph</c> в токен не попадает. Сертификат и токен устройства из запроса
/// не проверяются и не сохраняются.
/// </summary>
public sealed class AauthTokenService
{
    /// <summary>Издатель токенов приложения.</summary>
    public const string Issuer = "aauth-lp1.ndas.srv.nintendo.net";

    /// <summary>Адрес набора ключей для проверки токенов приложения.</summary>
    public const string KeysUrl = "https://acert-lp1.ndas.srv.nintendo.net/keys";

    /// <summary>Срок действия токенов в секундах: сутки, как у настоящего сервера.</summary>
    public const long TokenLifetimeSeconds = 86400;

    private readonly JwtWriter _writer;
    private readonly IConsoleRandom _random;
    private readonly TimeProvider _clock;

    /// <summary>Создаёт службу токенов aauth.</summary>
    public AauthTokenService(JwtWriter writer, IConsoleRandom random, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(clock);
        _writer = writer;
        _random = random;
        _clock = clock;
    }

    /// <summary>Выдаёт токен приложения.</summary>
    /// <param name="applicationId">Идентификатор приложения из запроса: поля <c>sub</c> и <c>ai</c>.</param>
    /// <param name="applicationVersion">Версия приложения из запроса: поле <c>av</c>.</param>
    public IssuedToken IssueApplicationToken(string applicationId, string applicationVersion)
    {
        ArgumentException.ThrowIfNullOrEmpty(applicationId);
        ArgumentException.ThrowIfNullOrEmpty(applicationVersion);

        var issuedAt = _clock.GetUtcNow().ToUnixTimeSeconds();
        var claims = new ApplicationTokenClaims(
            applicationId,
            issuedAt + TokenLifetimeSeconds,
            issuedAt,
            Issuer,
            TokenIdentifier.New(_random),
            new ApplicationTokenNintendo(applicationId, applicationVersion, issuedAt, ConsoleIdentity.EnvironmentId, ConsoleIdentity.FreePlayPolicy));
        return new IssuedToken(_writer.Write(KeysUrl, claims).Compact, TokenLifetimeSeconds);
    }
}
