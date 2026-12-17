using System.Text.Json;
using RunX.ConsoleServices.Ports;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Выдача и проверка кодов привязки консоли. Страница входа в браузере консоли сейчас
/// не открывается, поэтому аккаунт RunX привязывается иначе: администратор выдаёт код
/// для аккаунта, владелец записывает его в файл модуля консоли, модуль передаёт код
/// консоли как результат браузера привязки, а консоль обменивает его на токен сессии
/// (<c>POST /connect/1.0.0/api/session_token</c>) и затем на токены аккаунта.
/// Код подписан ключом сервера, действует сутки и может обмениваться многократно,
/// пока не истёк: консоль повторяет обмен при сбое сети.
/// </summary>
public sealed class AccountLinkCodeService
{
    /// <summary>Издатель кода: отличает код привязки от остальных токенов сервера.</summary>
    public const string Issuer = "runx:console-link-code";

    /// <summary>Аудитория кода до обмена: консоль присылает идентификатор клиента при обмене.</summary>
    public const string PlaceholderAudience = "runx:console-link-code";

    /// <summary>Тип токена кода привязки.</summary>
    public const string TokenType = "link_code";

    /// <summary>Срок действия кода.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    /// <summary>Наибольшая длина идентификатора клиента из запроса обмена.</summary>
    public const int MaxClientIdLength = 64;

    private readonly LinkCodeToken _tokens;
    private readonly IConsoleRandom _random;
    private readonly IConsoleDigest _digest;
    private readonly IAccountDirectory _accounts;
    private readonly TimeProvider _clock;

    /// <summary>Создаёт сценарий кодов привязки.</summary>
    public AccountLinkCodeService(
        LinkCodeToken tokens,
        IConsoleRandom random,
        IConsoleDigest digest,
        IAccountDirectory accounts,
        TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(digest);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(clock);
        _tokens = tokens;
        _random = random;
        _digest = digest;
        _accounts = accounts;
        _clock = clock;
    }

    /// <summary>Выдаёт код привязки для активного аккаунта RunX.</summary>
    public AccountLinkCode Issue(AccountDirectoryEntry account)
    {
        ArgumentNullException.ThrowIfNull(account);

        var now = _clock.GetUtcNow();
        var expiresAt = now + Lifetime;
        var accountId = account.AccountId;
        var claims = new AccountLinkCodeClaims(
            Issuer,
            ConsoleAccountIds.NintendoAccountId(accountId, _digest),
            PlaceholderAudience,
            expiresAt.ToUnixTimeSeconds(),
            now.ToUnixTimeSeconds(),
            TokenIdentifier.New(_random),
            TokenType,
            accountId.Value.ToString("x16", System.Globalization.CultureInfo.InvariantCulture));
        return new AccountLinkCode(_tokens.Write(claims), expiresAt);
    }

    /// <summary>
    /// Проверяет код привязки: подпись, срок, тип и состояние аккаунта. Значение кода
    /// в журнал не попадает.
    /// </summary>
    /// <returns>Субъект токенов аккаунта или null, если код неверен, истёк или аккаунт недоступен.</returns>
    public async Task<AccountTokenSubject?> ReadActiveAsync(string code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);

        if (!_tokens.Verify(code))
        {
            return null;
        }

        AccountTokenSubject subject;
        try
        {
            var payload = JsonWebToken.Parse(code).Payload;
            if (!payload.TryGetProperty("typ", out var type) || type.ValueKind != JsonValueKind.String || type.GetString() != TokenType
                || !payload.TryGetProperty("exp", out var expires) || !expires.TryGetInt64(out var expiresAt)
                || expiresAt <= _clock.GetUtcNow().ToUnixTimeSeconds())
            {
                return null;
            }

            subject = AccountTokenSubject.FromPayload(payload);
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return null;
        }

        // Идентификатор для консоли обязан совпадать с выведенным из аккаунта: иначе полезная нагрузка подделана.
        if (!string.Equals(subject.NintendoAccountId, ConsoleAccountIds.NintendoAccountId(subject.AccountId, _digest), StringComparison.OrdinalIgnoreCase)
            || await _accounts.FindActiveAsync(subject.AccountId, cancellationToken) is null)
        {
            return null;
        }

        return subject;
    }

    /// <summary>Идентификатор клиента из запроса обмена, если он пригоден для поля <c>aud</c> токенов.</summary>
    public static string? NormalizeClientId(string? clientId)
    {
        if (string.IsNullOrEmpty(clientId) || clientId.Length > MaxClientIdLength)
        {
            return null;
        }

        foreach (var symbol in clientId)
        {
            if (!(char.IsAsciiLetterOrDigit(symbol) || symbol is '.' or '-' or '_' or ':' or '+'))
            {
                return null;
            }
        }

        return clientId;
    }
}
