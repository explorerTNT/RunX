using System.Buffers.Text;
using System.Text;
using RunX.ConsoleServices.Ports;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Выдача и проверка кодов привязки консоли. Страница входа в браузере консоли сейчас
/// не открывается, поэтому аккаунт RunX привязывается иначе: администратор выдаёт код
/// для аккаунта, владелец записывает его в файл модуля консоли, модуль передаёт код
/// консоли как результат браузера привязки (код авторизации в адресе возврата), а консоль
/// обменивает его на токены аккаунта (<c>POST /connect/1.0.0/api/token</c>, способ
/// <c>authorization_code</c>). Код это случайная строка: на сервере хранится только хеш
/// её значения. Код действует сутки и обменивается многократно, пока не истёк: консоль
/// повторяет обмен при сбое сети.
/// </summary>
public sealed class AccountLinkCodeService
{
    /// <summary>
    /// Идентификатор клиента консоли на сервере аккаунтов (открытая таблица известных
    /// клиентов, NxAccount): консоль присылает его в адресе страницы входа и ждёт его
    /// в поле <c>aud</c> полученных токенов.
    /// </summary>
    public const string ConsoleClientId = "6ffd70c434d303c8";

    /// <summary>Срок действия кода.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    /// <summary>Число случайных байтов в значении кода: 43 знака base64url.</summary>
    public const int CodeBytes = 32;

    /// <summary>Наибольшая длина идентификатора клиента из запроса обмена.</summary>
    public const int MaxClientIdLength = 64;

    private readonly ILinkCodeStore _store;
    private readonly IConsoleRandom _random;
    private readonly IConsoleDigest _digest;
    private readonly IAccountDirectory _accounts;
    private readonly TimeProvider _clock;

    /// <summary>Создаёт сценарий кодов привязки.</summary>
    public AccountLinkCodeService(
        ILinkCodeStore store,
        IConsoleRandom random,
        IConsoleDigest digest,
        IAccountDirectory accounts,
        TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(digest);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(clock);
        _store = store;
        _random = random;
        _digest = digest;
        _accounts = accounts;
        _clock = clock;
    }

    /// <summary>Выдаёт код привязки для аккаунта RunX и сохраняет запись о нём.</summary>
    public async Task<AccountLinkCode> IssueAsync(AccountDirectoryEntry account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);

        var now = _clock.GetUtcNow();
        var expiresAt = now + Lifetime;
        var value = Base64Url.EncodeToString(_random.NextBytes(CodeBytes));
        await _store.SaveAsync(new AccountLinkCodeEntry(Hash(value), account.AccountId, expiresAt), cancellationToken);
        return new AccountLinkCode(value, expiresAt);
    }

    /// <summary>
    /// Проверяет код привязки: запись о нём, срок и состояние аккаунта. Значение кода
    /// в журнал не попадает.
    /// </summary>
    /// <returns>Субъект токенов аккаунта или null, если код неизвестен, истёк или аккаунт недоступен.</returns>
    public async Task<AccountTokenSubject?> ReadActiveAsync(string code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (code.Length == 0)
        {
            return null;
        }

        var entry = await _store.FindActiveAsync(Hash(code), cancellationToken);
        if (entry is null || await _accounts.FindActiveAsync(entry.AccountId, cancellationToken) is null)
        {
            return null;
        }

        return new AccountTokenSubject(
            entry.AccountId,
            ConsoleAccountIds.NintendoAccountId(entry.AccountId, _digest),
            ConsoleClientId,
            null);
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

    private string Hash(string code) => Convert.ToHexStringLower(_digest.Sha256(Encoding.UTF8.GetBytes(code)));
}
