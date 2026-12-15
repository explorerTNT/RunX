using RunX.Devices;
using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests.Support.Devices;

/// <summary>
/// Готовый набор для теста Devices: тестовый набор Identity (хранилища в памяти, управляемые
/// часы), хранилища Devices в памяти, каталог сессий поверх хранилищ Identity и сервисы,
/// собранные фабрикой <see cref="DevicesModule"/>. Часы и генератор случайности общие
/// для обоих модулей.
/// </summary>
internal sealed class DevicesTestContext
{
    private DevicesTestContext(
        IdentityTestContext identity,
        DevicesOptions options,
        RecordingDeviceAudit audit,
        MemoryDeviceUnitOfWork unitOfWork,
        MemoryDeviceRepository devices,
        MemoryDeviceChallengeStore challenges,
        MemoryDeviceSessionStore deviceSessions,
        MemoryDeviceSessionDirectory sessionDirectory,
        DevicesServices services)
    {
        Identity = identity;
        Options = options;
        Audit = audit;
        UnitOfWork = unitOfWork;
        Devices = devices;
        Challenges = challenges;
        DeviceSessions = deviceSessions;
        SessionDirectory = sessionDirectory;
        Services = services;
    }

    /// <summary>Тестовый набор Identity: регистрация, вход по паролю, хранилища, часы.</summary>
    public IdentityTestContext Identity { get; }

    /// <summary>Настройки, с которыми собраны сервисы.</summary>
    public DevicesOptions Options { get; }

    /// <summary>Аудит Devices.</summary>
    public RecordingDeviceAudit Audit { get; }

    /// <summary>Единица работы Devices с журналом операций.</summary>
    public MemoryDeviceUnitOfWork UnitOfWork { get; }

    /// <summary>Хранилище устройств.</summary>
    public MemoryDeviceRepository Devices { get; }

    /// <summary>Хранилище вызовов.</summary>
    public MemoryDeviceChallengeStore Challenges { get; }

    /// <summary>Учёт сессий устройств.</summary>
    public MemoryDeviceSessionStore DeviceSessions { get; }

    /// <summary>Каталог сессий Identity.</summary>
    public MemoryDeviceSessionDirectory SessionDirectory { get; }

    /// <summary>Сервисы Devices.</summary>
    public DevicesServices Services { get; private set; }

    /// <summary>Управляемые часы, общие для Identity и Devices.</summary>
    public ManualIdentityClock Clock => Identity.Clock;

    /// <summary>Число сессий вида Device в хранилище Identity: сессии входа по паролю не считаются.</summary>
    public int DeviceSessionCount => Identity.Sessions.Sessions.Count(session => session.Kind == SessionKind.Device);

    /// <summary>
    /// Создаёт набор. Без аргументов берутся настройки по документу и настоящий стойкий генератор.
    /// </summary>
    public static DevicesTestContext Create(DevicesOptions? options = null, ISecretGenerator? secrets = null)
    {
        var identity = IdentityTestContext.Create(secrets: secrets);
        var audit = new RecordingDeviceAudit();
        var unitOfWork = new MemoryDeviceUnitOfWork();
        var devices = new MemoryDeviceRepository(unitOfWork);
        var challenges = new MemoryDeviceChallengeStore(unitOfWork);
        var deviceSessions = new MemoryDeviceSessionStore(unitOfWork);
        var sessionDirectory = new MemoryDeviceSessionDirectory(identity.Sessions, identity.Accounts, identity.Clock);
        var settings = options ?? new DevicesOptions();
        var services = Build(settings, identity, audit, unitOfWork, devices, challenges, deviceSessions, sessionDirectory);
        return new DevicesTestContext(
            identity, settings, audit, unitOfWork, devices, challenges, deviceSessions, sessionDirectory, services);
    }

    /// <summary>
    /// Пересобирает сервисы Devices на тех же хранилищах, часах и аудите с другими портами Identity.
    /// Нужно для проверок, где Identity ведёт себя нестандартно.
    /// </summary>
    public DevicesServices RebuildServices(
        DevicesOptions? options = null,
        IAccountDirectory? accountDirectory = null,
        ISessionIssuer? sessionIssuer = null,
        IDeviceSessionDirectory? sessionDirectory = null)
    {
        var settings = options ?? Options;
        Services = Build(
            settings,
            Identity,
            Audit,
            UnitOfWork,
            Devices,
            Challenges,
            DeviceSessions,
            sessionDirectory ?? SessionDirectory,
            accountDirectory,
            sessionIssuer);
        return Services;
    }

    /// <summary>Регистрирует аккаунт и возвращает его.</summary>
    public Task<Account> RegisterAsync(string nickname) => Identity.RegisterAsync(nickname);

    /// <summary>Выполняет вход по паролю и возвращает идентификатор сессии вида User и строку токена.</summary>
    public async Task<(ulong SessionId, string Token)> SignInUserAsync(string nickname)
    {
        var token = await Identity.SignInAsync(nickname);
        var session = Identity.Sessions.Sessions[^1];
        Assert.Equal(SessionKind.User, session.Kind);
        return (session.Id, token);
    }

    /// <summary>Привязывает устройство к аккаунту из сессии вида User и возвращает его, если привязка прошла.</summary>
    public Task<DevicesResult<Device>> TryBindAsync(Account account, ulong sessionId, DeviceTestKey key, string? label = null) =>
        Services.Binding.BindAsync(account.Id, sessionId, key.PublicKeySpki, label, CancellationToken.None);

    /// <summary>Привязывает устройство и возвращает его. Привязка обязана пройти.</summary>
    public async Task<Device> BindAsync(Account account, ulong sessionId, DeviceTestKey key, string? label = null)
    {
        var result = await TryBindAsync(account, sessionId, key, label);
        Assert.True(result.IsSuccess, $"Привязка не прошла: {result.Error}.");
        return result.Value;
    }

    /// <summary>Регистрирует аккаунт, входит по паролю и привязывает устройство: готовое устройство для сценария.</summary>
    public async Task<Device> BindNewDeviceAsync(string nickname, DeviceTestKey key, string? label = null)
    {
        var account = await RegisterAsync(nickname);
        var (sessionId, _) = await SignInUserAsync(nickname);
        return await BindAsync(account, sessionId, key, label);
    }

    /// <summary>Запрашивает вызов для ключа и возвращает его. Вызов обязан быть выдан.</summary>
    public async Task<DeviceChallenge> CreateChallengeAsync(DeviceTestKey key)
    {
        var result = await Services.Challenge.CreateAsync(key.PublicKeySpki, CancellationToken.None);
        Assert.True(result.IsSuccess, $"Вызов не выдан: {result.Error}.");
        return result.Value;
    }

    /// <summary>Подписывает вызов ключом и выполняет вход по ключу.</summary>
    public Task<DevicesResult<DeviceSignInResult>> SignInByDeviceAsync(DeviceChallenge challenge, DeviceTestKey key) =>
        Services.SignIn.SignInAsync(challenge.Id, key.SignIn(challenge), CancellationToken.None);

    /// <summary>Отзывает устройство от имени владельца и возвращает отозванное устройство. Отзыв обязан пройти.</summary>
    public async Task<Device> RevokeAsync(Device device)
    {
        var result = await Services.Revocation.RevokeAsync(device.OwnerId, device.Id, CancellationToken.None);
        Assert.True(result.IsSuccess, $"Отзыв не прошёл: {result.Error}.");
        return result.Value;
    }

    private static DevicesServices Build(
        DevicesOptions options,
        IdentityTestContext identity,
        RecordingDeviceAudit audit,
        MemoryDeviceUnitOfWork unitOfWork,
        MemoryDeviceRepository devices,
        MemoryDeviceChallengeStore challenges,
        MemoryDeviceSessionStore deviceSessions,
        IDeviceSessionDirectory sessionDirectory,
        IAccountDirectory? accountDirectory = null,
        ISessionIssuer? sessionIssuer = null) =>
        DevicesModule.CreateServices(
            new DevicesStores(devices, challenges, deviceSessions, unitOfWork),
            accountDirectory ?? identity.Services.AccountDirectory,
            sessionIssuer ?? identity.Services.SessionIssuer,
            sessionDirectory,
            options,
            identity.Clock,
            audit,
            identity.Secrets);
}
