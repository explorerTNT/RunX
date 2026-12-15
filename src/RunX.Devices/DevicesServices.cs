using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.Identity.Ports;

namespace RunX.Devices;

/// <summary>
/// Набор сервисов Devices за интерфейсами портов и сценариями домена: то, с чем работает
/// код, использующий модуль. Конструктор открыт, чтобы можно было собрать собственный набор
/// с заменёнными адаптерами.
/// </summary>
public sealed class DevicesServices
{
    /// <summary>Создаёт набор сервисов. Все сервисы обязательны.</summary>
    public DevicesServices(
        DevicesOptions options,
        IIdentityClock clock,
        ISecretGenerator secrets,
        IDeviceAudit audit,
        IDeviceKeyVerifier keyVerifier,
        IDeviceSessionDirectory sessionDirectory,
        DeviceBindingService binding,
        DeviceChallengeService challenge,
        DeviceSignInService signIn,
        DeviceRevocationService revocation)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(secrets);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentNullException.ThrowIfNull(keyVerifier);
        ArgumentNullException.ThrowIfNull(sessionDirectory);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(challenge);
        ArgumentNullException.ThrowIfNull(signIn);
        ArgumentNullException.ThrowIfNull(revocation);

        Options = options;
        Clock = clock;
        Secrets = secrets;
        Audit = audit;
        KeyVerifier = keyVerifier;
        SessionDirectory = sessionDirectory;
        Binding = binding;
        Challenge = challenge;
        SignIn = signIn;
        Revocation = revocation;
    }

    /// <summary>Настройки, с которыми работают сервисы набора.</summary>
    public DevicesOptions Options { get; }

    /// <summary>Часы: текущее время UTC.</summary>
    public IIdentityClock Clock { get; }

    /// <summary>Источник случайных идентификаторов и вызовов.</summary>
    public ISecretGenerator Secrets { get; }

    /// <summary>Аудит событий безопасности.</summary>
    public IDeviceAudit Audit { get; }

    /// <summary>Проверка ключа и подписи устройства.</summary>
    public IDeviceKeyVerifier KeyVerifier { get; }

    /// <summary>Каталог сессий Identity: проверка действующей сессии.</summary>
    public IDeviceSessionDirectory SessionDirectory { get; }

    /// <summary>Сценарий привязки устройства.</summary>
    public DeviceBindingService Binding { get; }

    /// <summary>Сценарий выдачи вызова на вход по ключу.</summary>
    public DeviceChallengeService Challenge { get; }

    /// <summary>Сценарий входа по ключу.</summary>
    public DeviceSignInService SignIn { get; }

    /// <summary>Сценарий отзыва устройства.</summary>
    public DeviceRevocationService Revocation { get; }
}
