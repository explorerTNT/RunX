using RunX.Devices;
using RunX.Devices.Domain;
using RunX.Identity.Adapters;
using RunX.Identity.Domain;
using RunX.SecurityTests.Support.Devices;

namespace RunX.SecurityTests;

/// <summary>
/// Общие данные и помощники проверок безопасности Devices. Все значения синтетические,
/// пары ключей генерируются в тестах.
/// </summary>
internal static class DevicesSecurityTestSupport
{
    /// <summary>Синтетический пароль Identity для тестов Devices.</summary>
    public const string Password = IdentitySecurityTestSupport.Password;

    /// <summary>Создаёт набор Identity и Devices на хранилищах в памяти с общими часами.</summary>
    public static DevicesSecurityStack Create(DevicesOptions? options = null)
    {
        var identity = IdentitySecurityTestSupport.Create();
        var store = new DevicesMemoryStore();
        var audit = new DevicesRecordingAudit();
        var directory = new DevicesSessionDirectory(identity.Store, identity.Clock);
        var services = DevicesModule.CreateServices(
            new DevicesStores(store, store, store, store),
            identity.Services.AccountDirectory,
            identity.Services.SessionIssuer,
            directory,
            options,
            identity.Clock,
            audit,
            secrets: new RandomSecretGenerator());
        return new DevicesSecurityStack(identity, services, store, audit, services.Secrets);
    }

    /// <summary>Регистрирует аккаунт и возвращает его.</summary>
    public static Task<Account> RegisterAsync(DevicesSecurityStack stack, string nickname) =>
        IdentitySecurityTestSupport.RegisterAsync(stack.Identity, nickname);

    /// <summary>Выполняет вход по паролю и возвращает идентификатор сессии вида User и строку токена.</summary>
    public static async Task<(ulong SessionId, string Token)> SignInAsync(DevicesSecurityStack stack, string nickname)
    {
        var token = await IdentitySecurityTestSupport.SignInAsync(stack.Identity, nickname);
        return (stack.IdentityStore.Sessions[^1].Id, token);
    }

    /// <summary>Привязывает устройство из сессии вида User и возвращает результат привязки.</summary>
    public static Task<DevicesResult<Device>> TryBindAsync(
        DevicesSecurityStack stack, AccountId accountId, ulong sessionId, DevicesTestKey key, string? label = null) =>
        stack.Services.Binding.BindAsync(accountId, sessionId, key.PublicKeySpki, label, CancellationToken.None);

    /// <summary>Регистрирует аккаунт, входит по паролю и привязывает устройство. Привязка обязана пройти.</summary>
    public static async Task<Device> BindNewDeviceAsync(DevicesSecurityStack stack, string nickname, DevicesTestKey key)
    {
        var account = await RegisterAsync(stack, nickname);
        var (sessionId, _) = await SignInAsync(stack, nickname);
        var result = await TryBindAsync(stack, account.Id, sessionId, key);
        Assert.True(result.IsSuccess, $"Привязка не прошла: {result.Error}.");
        return result.Value;
    }

    /// <summary>Запрашивает вызов для ключа. Вызов обязан быть выдан.</summary>
    public static async Task<DeviceChallenge> ChallengeAsync(DevicesSecurityStack stack, DevicesTestKey key)
    {
        var result = await stack.Services.Challenge.CreateAsync(key.PublicKeySpki, CancellationToken.None);
        Assert.True(result.IsSuccess, $"Вызов не выдан: {result.Error}.");
        return result.Value;
    }

    /// <summary>Подписывает вызов ключом и выполняет вход по ключу.</summary>
    public static Task<DevicesResult<DeviceSignInResult>> SignInByDeviceAsync(
        DevicesSecurityStack stack, DeviceChallenge challenge, DevicesTestKey key) =>
        stack.Services.SignIn.SignInAsync(challenge.Id, key.SignIn(challenge), CancellationToken.None);
}
