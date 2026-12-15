using RunX.Devices.Adapters;
using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.Identity.Adapters;
using RunX.Identity.Ports;

namespace RunX.Devices;

/// <summary>
/// Фабрика конфигурации Devices: единственное место, где ядро соединяется с адаптерами.
/// Ядро (домен и порты) не ссылается на адаптеры, поэтому хранилище, криптография, время
/// и аудит заменяются без правки ядра: достаточно собрать другой набор сервисов.
/// </summary>
/// <remarks>
/// Набор по умолчанию: проверка ключа и подписи стандартной библиотекой, системный стойкий
/// генератор, системные часы и аудит без записи. Хранилища передаются обязательным аргументом:
/// модуль сам их не выбирает. Порты Identity (каталог аккаунтов, выдача сессий) приходят из
/// Identity обязательными аргументами. Каталог сессий тоже передаётся: публичные порты Identity
/// не позволяют найти сессию по идентификатору, поэтому его реализация читает сессии Identity
/// из инфраструктуры.
/// </remarks>
public static class DevicesModule
{
    /// <summary>
    /// Создаёт набор сервисов Devices по хранилищам, портам Identity и настройкам.
    /// Необязательные аргументы заменяют адаптеры по умолчанию.
    /// </summary>
    public static DevicesServices CreateServices(
        DevicesStores stores,
        IAccountDirectory accountDirectory,
        ISessionIssuer sessionIssuer,
        IDeviceSessionDirectory sessionDirectory,
        DevicesOptions? options = null,
        IIdentityClock? clock = null,
        IDeviceAudit? audit = null,
        ISecretGenerator? secrets = null,
        IDeviceKeyVerifier? keyVerifier = null)
    {
        ArgumentNullException.ThrowIfNull(stores);
        ArgumentNullException.ThrowIfNull(stores.Devices);
        ArgumentNullException.ThrowIfNull(stores.Challenges);
        ArgumentNullException.ThrowIfNull(stores.Sessions);
        ArgumentNullException.ThrowIfNull(stores.UnitOfWork);
        ArgumentNullException.ThrowIfNull(accountDirectory);
        ArgumentNullException.ThrowIfNull(sessionIssuer);
        ArgumentNullException.ThrowIfNull(sessionDirectory);

        var settings = options ?? new DevicesOptions();
        settings.EnsureValid();

        // Часы и генератор по умолчанию берутся из адаптеров Identity: в хосте туда передаётся
        // один экземпляр на оба модуля, чтобы время и случайность были согласованы.
        var effectiveClock = clock ?? new SystemIdentityClock();
        var effectiveAudit = audit ?? new NullDeviceAudit();
        var effectiveSecrets = secrets ?? new RandomSecretGenerator();
        var effectiveKeyVerifier = keyVerifier ?? new EcdsaDeviceKeyVerifier();

        return new DevicesServices(
            settings,
            effectiveClock,
            effectiveSecrets,
            effectiveAudit,
            effectiveKeyVerifier,
            sessionDirectory,
            new DeviceBindingService(
                stores.Devices, stores.UnitOfWork, sessionDirectory, effectiveKeyVerifier, effectiveSecrets,
                effectiveClock, effectiveAudit, settings),
            new DeviceChallengeService(
                stores.Devices, stores.Challenges, effectiveKeyVerifier, effectiveSecrets, effectiveClock, effectiveAudit, settings),
            new DeviceSignInService(
                stores.Devices, stores.Challenges, stores.Sessions, effectiveKeyVerifier, accountDirectory,
                sessionIssuer, effectiveClock, effectiveAudit),
            new DeviceRevocationService(
                stores.Devices, stores.Sessions, sessionIssuer, effectiveClock, effectiveAudit));
    }
}
