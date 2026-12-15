using RunX.Identity.Adapters;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.Identity;

/// <summary>
/// Фабрика конфигурации Identity: единственное место, где ядро соединяется с адаптерами.
/// Ядро (домен и порты) не ссылается на адаптеры, поэтому хранилище, криптография, время
/// и аудит заменяются без правки ядра: достаточно собрать другой набор сервисов.
/// </summary>
/// <remarks>
/// Набор по умолчанию: PBKDF2-HMAC-SHA256 для паролей, системный стойкий генератор,
/// SHA-256 для токенов, системные часы и аудит без записи. Хранилища передаются обязательным
/// аргументом: модуль сам их не выбирает. Для собственных адаптеров создайте
/// <see cref="IdentityServices"/> напрямую.
/// </remarks>
public static class IdentityModule
{
    /// <summary>
    /// Создаёт набор сервисов Identity по хранилищам и настройкам. Необязательные аргументы
    /// заменяют адаптеры по умолчанию.
    /// </summary>
    public static IdentityServices CreateServices(
        IdentityStores stores,
        IdentityOptions? options = null,
        IIdentityClock? clock = null,
        IIdentityAudit? audit = null,
        ISecretGenerator? secrets = null,
        IPasswordHasher? passwordHasher = null,
        ITokenHasher? tokenHasher = null)
    {
        ArgumentNullException.ThrowIfNull(stores);
        ArgumentNullException.ThrowIfNull(stores.Accounts);
        ArgumentNullException.ThrowIfNull(stores.Passwords);
        ArgumentNullException.ThrowIfNull(stores.Sessions);
        ArgumentNullException.ThrowIfNull(stores.UnitOfWork);

        var settings = options ?? new IdentityOptions();
        settings.EnsureValid();

        var effectiveClock = clock ?? new SystemIdentityClock();
        var effectiveAudit = audit ?? new NullIdentityAudit();
        var effectiveSecrets = secrets ?? new RandomSecretGenerator();
        var effectivePasswordHasher = passwordHasher ?? new Pbkdf2PasswordHasher(settings);
        var effectiveTokenHasher = tokenHasher ?? new Sha256TokenHasher();

        var issuer = new SessionIssuer(
            stores.Accounts, stores.Sessions, effectiveTokenHasher, effectiveSecrets, effectiveClock, settings.SessionLifetime);
        var revocation = new SessionRevocationService(stores.Sessions, effectiveAudit, effectiveClock);

        return new IdentityServices(
            settings,
            effectiveClock,
            effectiveSecrets,
            effectivePasswordHasher,
            effectiveTokenHasher,
            effectiveAudit,
            new RegistrationService(
                stores.Accounts, stores.Passwords, effectivePasswordHasher, effectiveSecrets, effectiveClock, stores.UnitOfWork, effectiveAudit),
            new SignInService(
                stores.Accounts, stores.Passwords, effectivePasswordHasher, effectiveSecrets, issuer, effectiveClock, effectiveAudit),
            new AccessTokenValidator(
                stores.Accounts, stores.Sessions, effectiveTokenHasher, effectiveAudit, effectiveClock, settings.ActivityUpdateInterval),
            revocation,
            new PasswordChangeService(
                stores.Accounts, stores.Passwords, stores.Sessions, effectivePasswordHasher, effectiveClock, stores.UnitOfWork, effectiveAudit),
            new AccountStatusService(
                stores.Accounts, stores.Passwords, stores.Sessions, effectiveClock, stores.UnitOfWork, effectiveAudit),
            new AccountDirectory(stores.Accounts),
            new AccountSessionIssuer(issuer, revocation),
            new SessionDirectory(stores.Sessions, effectiveClock));
    }
}
