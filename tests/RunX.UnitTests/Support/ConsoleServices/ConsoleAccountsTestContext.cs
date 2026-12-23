using System.Text.Json;
using RunX.ConsoleServices;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServices.Ports;
using RunX.Identity;
using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests.Support.ConsoleServices;

/// <summary>
/// Готовый набор для проверок привязки аккаунта RunX к консоли: ключ подписи теста,
/// управляемые часы, детерминированный генератор, хранилища в памяти и сценарии BaaS
/// и Accounts, собранные на них. Вход и регистрация идут через настоящие сценарии
/// Identity с быстрым хешированием.
/// </summary>
internal sealed class ConsoleAccountsTestContext : IDisposable
{
    /// <summary>Синтетический пароль аккаунта RunX для тестов.</summary>
    public const string Password = "correct-horse-battery";

    /// <summary>Синтетический ник для тестов.</summary>
    public const string Nickname = "Player";

    private readonly IdentityTestContext _identity;

    private ConsoleAccountsTestContext(IdentityTestContext identity, ConsoleServicesOptions options)
    {
        _identity = identity;
        Options = options;
        Signer = TestTokenKey.CreateSigner();
        Writer = new JwtWriter(Signer);
        Keys = new ConsoleIssuerKeys(Signer, Digest);
        BaasStore = new InMemoryBaasAccountStore();
        CodeStore = new InMemoryAuthorizationCodeStore(Clock);
        Directory = new ControllableAccountDirectory();
        Reader = new AccountTokenReader(Signer, Digest, Clock);
        BaasTokens = new BaasTokenService(Writer, Keys, Random, Clock);
        BaasUsers = new BaasAccountService(BaasStore, Reader, Directory, Random, Digest, Clock);
        BaasLogins = new BaasLoginService(BaasStore, BaasTokens, BaasUsers, Reader, Directory, Digest, Clock, options);
        TokenIssuer = new AccountTokenIssuer(Writer, Keys, Random, Digest, Clock);
        LinkCodeStore = new InMemoryLinkCodeStore(Clock);
        LinkCodes = new AccountLinkCodeService(LinkCodeStore, Random, Digest, Directory, Clock);
        TokenService = new AccountTokenService(CodeStore, TokenIssuer, Reader, Directory, Digest, LinkCodes, Clock);
        Authorizations = new AccountAuthorizationService(
            identity.Services.SignIn, identity.Services.Registration, CodeStore, Directory, TokenIssuer, Random, Digest, Clock);
        Aauth = new AauthTokenService(Writer, Random, Clock);
    }

    /// <summary>Часы.</summary>
    public ManualTimeProvider Clock { get; } = new();

    /// <summary>Генератор.</summary>
    public SequentialConsoleRandom Random { get; } = new();

    /// <summary>Дайджест.</summary>
    public SystemConsoleDigest Digest { get; } = new();

    /// <summary>Настройки модуля.</summary>
    public ConsoleServicesOptions Options { get; }

    /// <summary>Ключ подписи теста: освобождается тестом.</summary>
    public RsaTokenSigner Signer { get; }

    /// <summary>Сборщик токенов.</summary>
    public JwtWriter Writer { get; }

    /// <summary>Ключи издателей.</summary>
    public ConsoleIssuerKeys Keys { get; }

    /// <summary>Хранилище BaaS.</summary>
    public InMemoryBaasAccountStore BaasStore { get; }

    /// <summary>Хранилище кодов.</summary>
    public InMemoryAuthorizationCodeStore CodeStore { get; }

    /// <summary>Каталог аккаунтов.</summary>
    public ControllableAccountDirectory Directory { get; }

    /// <summary>Читатель токенов Accounts.</summary>
    public AccountTokenReader Reader { get; }

    /// <summary>Токены BaaS.</summary>
    public BaasTokenService BaasTokens { get; }

    /// <summary>Пользователи BaaS.</summary>
    public BaasAccountService BaasUsers { get; }

    /// <summary>Вход и привязка BaaS.</summary>
    public BaasLoginService BaasLogins { get; }

    /// <summary>Выдача токенов Accounts.</summary>
    public AccountTokenIssuer TokenIssuer { get; }

    /// <summary>Хранилище кодов привязки.</summary>
    public InMemoryLinkCodeStore LinkCodeStore { get; }

    /// <summary>Коды привязки консоли.</summary>
    public AccountLinkCodeService LinkCodes { get; }

    /// <summary>Обмен кодов и токенов Accounts.</summary>
    public AccountTokenService TokenService { get; }

    /// <summary>Страница входа.</summary>
    public AccountAuthorizationService Authorizations { get; }

    /// <summary>Токены приложения aauth.</summary>
    public AauthTokenService Aauth { get; }

    /// <summary>Сценарии Identity.</summary>
    public IdentityServices Identity => _identity.Services;

    /// <summary>
    /// Создаёт набор. Без аргументов настройки модуля по умолчанию: привязка переносит
    /// аккаунт устройства к постоянному пользователю.
    /// </summary>
    public static ConsoleAccountsTestContext Create(ConsoleServicesOptions? options = null) =>
        new(IdentityTestContext.Create(), options ?? new ConsoleServicesOptions());

    /// <summary>Регистрирует аккаунт RunX через Identity и делает его известным каталогу.</summary>
    public async Task<Account> RegisterAsync(string nickname = Nickname)
    {
        var account = await _identity.RegisterAsync(nickname);
        Directory.Add(account.Id, account.Nickname.Display);
        return account;
    }

    /// <summary>Запрос авторизации консоли, как его присылает страница входа.</summary>
    public static AccountAuthorizationRequest Request(string state = "state-123", string nonce = "nonce-456") =>
        AccountAuthorizationRequest.Parse(
        [
            new KeyValuePair<string, string?>("client_id", "6ffd70c434d303c8"),
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://account.nx.sys"),
            new KeyValuePair<string, string?>("response_type", "code"),
            new KeyValuePair<string, string?>("scope", "nx"),
            new KeyValuePair<string, string?>("state", state),
            new KeyValuePair<string, string?>("nonce", nonce),
            new KeyValuePair<string, string?>("theme", "login_form"),
        ]);

    /// <summary>Выполняет вход на странице и возвращает значение кода авторизации.</summary>
    public async Task<string> SignInForCodeAsync(string nickname = Nickname, string password = Password)
    {
        var result = await Authorizations.SignInAsync(Request(), nickname, password, CancellationToken.None);
        Assert.True(result.Granted, $"Вход на странице не удался: {result.Error}.");
        return result.CodeValue!;
    }

    /// <summary>Выдаёт код привязки консоли для аккаунта и возвращает его значение.</summary>
    public async Task<string> IssueLinkCodeAsync(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        var issued = await LinkCodes.IssueAsync(new AccountDirectoryEntry(account.Id, account.Nickname.Display), CancellationToken.None);
        return issued.Code;
    }

    /// <summary>Выдаёт идентификатор аккаунта Accounts для привязки.</summary>
    public AccountTokenSubject SubjectOf(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return new AccountTokenSubject(account.Id, ConsoleAccountIds.NintendoAccountId(account.Id, Digest), "6ffd70c434d303c8", null);
    }

    /// <summary>Выдаёт субъект токенов Accounts по идентификатору аккаунта.</summary>
    public AccountTokenSubject SubjectFor(AccountId accountId) =>
        new(accountId, ConsoleAccountIds.NintendoAccountId(accountId, Digest), "6ffd70c434d303c8", null);

    /// <summary>Разбирает полезную нагрузку токена.</summary>
    public static JsonElement Payload(string token) => JsonWebToken.Parse(token).Payload;

    /// <summary>Разбирает заголовок токена.</summary>
    public static JsonElement Header(string token) => JsonWebToken.Parse(token).Header;

    /// <summary>Освобождает ключ подписи теста.</summary>
    public void Dispose() => Signer.Dispose();
}
