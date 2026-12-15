using RunX.Identity;
using RunX.Identity.Adapters;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.UnitTests.Support.Identity;

/// <summary>
/// Готовый набор для теста: хранилища в памяти, управляемые часы, записывающий аудит
/// и сервисы, собранные фабрикой <see cref="IdentityModule"/>. Хеширование идёт с малым
/// числом итераций, чтобы тесты не ждали PBKDF2; параметры читаются из строки хеша,
/// поэтому снижение итераций на проверяемые правила не влияет.
/// </summary>
internal sealed class IdentityTestContext
{
    private IdentityTestContext(
        ManualIdentityClock clock,
        RecordingIdentityAudit audit,
        MemoryUnitOfWork unitOfWork,
        ISecretGenerator secrets,
        MemoryAccountRepository accounts,
        MemoryPasswordRepository passwords,
        MemorySessionRepository sessions,
        CountingPasswordHasher hasher,
        IdentityServices services)
    {
        Clock = clock;
        Audit = audit;
        UnitOfWork = unitOfWork;
        Secrets = secrets;
        Accounts = accounts;
        Passwords = passwords;
        Sessions = sessions;
        Hasher = hasher;
        Services = services;
    }

    /// <summary>Синтетический пароль для тестов: 21 байт.</summary>
    public const string Password = "correct-horse-battery";

    /// <summary>Второй синтетический пароль: отличается от первого.</summary>
    public const string OtherPassword = "another-passphrase-9";

    /// <summary>Быстрые настройки: минимально допустимое число итераций.</summary>
    public static IdentityOptions FastOptions { get; } = new() { PasswordIterations = IdentityOptions.MinPasswordIterations };

    /// <summary>Часы.</summary>
    public ManualIdentityClock Clock { get; }

    /// <summary>Аудит.</summary>
    public RecordingIdentityAudit Audit { get; }

    /// <summary>Единица работы с журналом операций.</summary>
    public MemoryUnitOfWork UnitOfWork { get; }

    /// <summary>Источник случайности.</summary>
    public ISecretGenerator Secrets { get; }

    /// <summary>Хранилище аккаунтов.</summary>
    public MemoryAccountRepository Accounts { get; }

    /// <summary>Хранилище учётных данных.</summary>
    public MemoryPasswordRepository Passwords { get; }

    /// <summary>Хранилище сессий.</summary>
    public MemorySessionRepository Sessions { get; }

    /// <summary>Считающий хешировщик.</summary>
    public CountingPasswordHasher Hasher { get; private set; }

    /// <summary>Сервисы Identity.</summary>
    public IdentityServices Services { get; private set; }

    /// <summary>
    /// Создаёт набор. Без аргументов берутся быстрые настройки и настоящий стойкий генератор.
    /// </summary>
    public static IdentityTestContext Create(IdentityOptions? options = null, ISecretGenerator? secrets = null)
    {
        var clock = new ManualIdentityClock();
        var audit = new RecordingIdentityAudit();
        var unitOfWork = new MemoryUnitOfWork();
        var generator = secrets ?? new RandomSecretGenerator();
        var accounts = new MemoryAccountRepository(unitOfWork);
        var passwords = new MemoryPasswordRepository(unitOfWork);
        var sessions = new MemorySessionRepository(unitOfWork);
        var hasher = new CountingPasswordHasher(new Pbkdf2PasswordHasher(options ?? FastOptions));
        var services = Build(options ?? FastOptions, hasher, new IdentityStores(accounts, passwords, sessions, unitOfWork), clock, audit, generator);
        return new IdentityTestContext(clock, audit, unitOfWork, generator, accounts, passwords, sessions, hasher, services);
    }

    /// <summary>
    /// Пересобирает сервисы с другими настройками на тех же хранилищах, часах и аудите.
    /// Нужно для проверки хеша по параметрам, которые изменились после регистрации.
    /// </summary>
    public void RebuildServices(IdentityOptions options)
    {
        Hasher = new CountingPasswordHasher(new Pbkdf2PasswordHasher(options));
        Services = Build(options, Hasher, new IdentityStores(Accounts, Passwords, Sessions, UnitOfWork), Clock, Audit, Secrets);
    }

    /// <summary>Регистрирует аккаунт и возвращает его.</summary>
    public async Task<Account> RegisterAsync(string nickname, string password = Password)
    {
        var result = await Services.Registration.RegisterAsync(nickname, password, CancellationToken.None);
        Assert.True(result.IsSuccess, $"Регистрация не прошла: {result.Error}.");
        return result.Value;
    }

    /// <summary>Выполняет вход и возвращает строку токена доступа.</summary>
    public async Task<string> SignInAsync(string nickname, string password = Password)
    {
        var result = await Services.SignIn.SignInAsync(nickname, password, CancellationToken.None);
        Assert.True(result.IsSuccess, $"Вход не прошёл: {result.Error}.");
        return result.Value.Session.Token.Value;
    }

    private static IdentityServices Build(
        IdentityOptions options,
        IPasswordHasher hasher,
        IdentityStores stores,
        IIdentityClock clock,
        IIdentityAudit audit,
        ISecretGenerator secrets) =>
        IdentityModule.CreateServices(stores, options, clock, audit, secrets, hasher);
}
