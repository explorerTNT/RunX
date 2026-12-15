using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.Identity;

/// <summary>
/// Набор сервисов Identity за интерфейсами портов и сценариями домена: то, с чем работает
/// код, использующий модуль. Конструктор открыт, чтобы можно было собрать собственный набор
/// с заменёнными адаптерами.
/// </summary>
public sealed class IdentityServices
{
    /// <summary>Создаёт набор сервисов. Все сервисы обязательны.</summary>
    public IdentityServices(
        IdentityOptions options,
        IIdentityClock clock,
        ISecretGenerator secrets,
        IPasswordHasher passwordHasher,
        ITokenHasher tokenHasher,
        IIdentityAudit audit,
        RegistrationService registration,
        SignInService signIn,
        AccessTokenValidator tokenValidator,
        SessionRevocationService sessionRevocation,
        PasswordChangeService passwordChange,
        AccountStatusService accountStatus,
        IAccountDirectory accountDirectory,
        ISessionIssuer sessionIssuer,
        ISessionDirectory sessionDirectory)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(secrets);
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(tokenHasher);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentNullException.ThrowIfNull(registration);
        ArgumentNullException.ThrowIfNull(signIn);
        ArgumentNullException.ThrowIfNull(tokenValidator);
        ArgumentNullException.ThrowIfNull(sessionRevocation);
        ArgumentNullException.ThrowIfNull(passwordChange);
        ArgumentNullException.ThrowIfNull(accountStatus);
        ArgumentNullException.ThrowIfNull(accountDirectory);
        ArgumentNullException.ThrowIfNull(sessionIssuer);
        ArgumentNullException.ThrowIfNull(sessionDirectory);

        Options = options;
        Clock = clock;
        Secrets = secrets;
        PasswordHasher = passwordHasher;
        TokenHasher = tokenHasher;
        Audit = audit;
        Registration = registration;
        SignIn = signIn;
        TokenValidator = tokenValidator;
        SessionRevocation = sessionRevocation;
        PasswordChange = passwordChange;
        AccountStatus = accountStatus;
        AccountDirectory = accountDirectory;
        SessionIssuer = sessionIssuer;
        SessionDirectory = sessionDirectory;
    }

    /// <summary>Настройки, с которыми работают сервисы набора.</summary>
    public IdentityOptions Options { get; }

    /// <summary>Часы: текущее время UTC.</summary>
    public IIdentityClock Clock { get; }

    /// <summary>Источник случайных идентификаторов и секретов.</summary>
    public ISecretGenerator Secrets { get; }

    /// <summary>Хеширование паролей.</summary>
    public IPasswordHasher PasswordHasher { get; }

    /// <summary>Хеширование токенов доступа.</summary>
    public ITokenHasher TokenHasher { get; }

    /// <summary>Аудит событий безопасности.</summary>
    public IIdentityAudit Audit { get; }

    /// <summary>Сценарий регистрации.</summary>
    public RegistrationService Registration { get; }

    /// <summary>Сценарий входа по нику и паролю.</summary>
    public SignInService SignIn { get; }

    /// <summary>Сценарий проверки токена доступа.</summary>
    public AccessTokenValidator TokenValidator { get; }

    /// <summary>Сценарий отзыва сессий.</summary>
    public SessionRevocationService SessionRevocation { get; }

    /// <summary>Сценарий смены пароля.</summary>
    public PasswordChangeService PasswordChange { get; }

    /// <summary>Сценарий смены состояния аккаунта.</summary>
    public AccountStatusService AccountStatus { get; }

    /// <summary>Порт доступа других модулей к активным аккаунтам.</summary>
    public IAccountDirectory AccountDirectory { get; }

    /// <summary>Порт выдачи и отзыва сессий для других модулей.</summary>
    public ISessionIssuer SessionIssuer { get; }

    /// <summary>Проверка сессий для других модулей.</summary>
    public ISessionDirectory SessionDirectory { get; }
}
