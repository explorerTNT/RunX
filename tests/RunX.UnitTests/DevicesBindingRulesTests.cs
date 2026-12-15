using System.Security.Cryptography;
using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.UnitTests.Support.Devices;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Правила привязки: ключ уникален во всей системе и навсегда (отозванное устройство ключ
/// не освобождает), не больше лимита устройств на аккаунт, проверка ключа и метки,
/// идентификатор устройства из генератора.
/// </summary>
public class DevicesBindingRulesTests
{
    [Fact]
    public async Task Bind_KeyAlreadyUsedByActiveDevice_Rejected()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        await context.BindNewDeviceAsync("First", key);
        var second = await context.RegisterAsync("Second");
        var (sessionId, _) = await context.SignInUserAsync("Second");
        context.UnitOfWork.Clear();

        var result = await context.TryBindAsync(second, sessionId, key);

        // Один ключ означает одно устройство, даже у другого аккаунта.
        Assert.Equal(DevicesError.KeyAlreadyUsed, result.Error);
        Assert.Single(context.Devices.Devices);
        Assert.Empty(context.UnitOfWork.Operations);
        var audit = Assert.Single(context.Audit.Events, e => e.Kind == DeviceAuditKind.BindingRejected);
        Assert.Equal(DevicesError.KeyAlreadyUsed, audit.Error);
        Assert.Equal(second.Id, audit.AccountId);
    }

    [Fact]
    public async Task Bind_KeyOfRevokedDevice_IsNotRebound()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var account = await context.RegisterAsync("Player");
        var (sessionId, _) = await context.SignInUserAsync("Player");
        var device = await context.BindAsync(account, sessionId, key);
        await context.RevokeAsync(device);

        var result = await context.TryBindAsync(account, sessionId, key);

        // Отзыв не освобождает ключ: иначе отозванное устройство привязывается снова.
        Assert.Equal(DevicesError.KeyAlreadyUsed, result.Error);
        Assert.Single(context.Devices.Devices);
        Assert.True(context.Devices.Devices[0].IsRevoked);
    }

    [Fact]
    public async Task Bind_DeviceLimitReached_RejectedWithoutDevice()
    {
        var context = DevicesTestContext.Create(new DevicesOptions { MaxDevicesPerAccount = 2 });
        var account = await context.RegisterAsync("Player");
        var (sessionId, _) = await context.SignInUserAsync("Player");
        using var firstKey = DeviceTestKey.CreateP256();
        using var secondKey = DeviceTestKey.CreateP256();
        using var thirdKey = DeviceTestKey.CreateP256();
        await context.BindAsync(account, sessionId, firstKey);
        await context.BindAsync(account, sessionId, secondKey);
        context.UnitOfWork.Clear();

        var result = await context.TryBindAsync(account, sessionId, thirdKey);

        Assert.Equal(DevicesError.DeviceLimitReached, result.Error);
        Assert.Equal(2, context.Devices.Devices.Count);

        // Лимит проверено в транзакции, запись откатана.
        Assert.Equal(["begin", "devices.add", "rollback"], context.UnitOfWork.Operations);
        Assert.False(context.UnitOfWork.IsOpen);
        var audit = Assert.Single(context.Audit.Events, e => e.Kind == DeviceAuditKind.BindingRejected);
        Assert.Equal(DevicesError.DeviceLimitReached, audit.Error);
    }

    [Fact]
    public async Task Bind_LimitCountsOnlyActiveDevices()
    {
        var context = DevicesTestContext.Create(new DevicesOptions { MaxDevicesPerAccount = 1 });
        var account = await context.RegisterAsync("Player");
        var (sessionId, _) = await context.SignInUserAsync("Player");
        using var firstKey = DeviceTestKey.CreateP256();
        using var secondKey = DeviceTestKey.CreateP256();
        var first = await context.BindAsync(account, sessionId, firstKey);
        var limited = await context.TryBindAsync(account, sessionId, secondKey);
        Assert.Equal(DevicesError.DeviceLimitReached, limited.Error);

        await context.RevokeAsync(first);

        // Отозванное устройство освобождает место в лимите.
        await context.BindAsync(account, sessionId, secondKey);
        Assert.Equal(2, context.Devices.Devices.Count);
    }

    [Fact]
    public async Task Bind_LimitAppliesPerAccount()
    {
        var context = DevicesTestContext.Create(new DevicesOptions { MaxDevicesPerAccount = 1 });
        using var aliceKey = DeviceTestKey.CreateP256();
        using var bobKey = DeviceTestKey.CreateP256();

        await context.BindNewDeviceAsync("Alice", aliceKey);
        await context.BindNewDeviceAsync("Bob", bobKey);

        Assert.Equal(2, context.Devices.Devices.Count);
    }

    [Fact]
    public async Task Bind_StoreRejectsAfterPrecheck_TransactionRolledBack()
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var (sessionId, _) = await context.SignInUserAsync("Player");
        using var key = DeviceTestKey.CreateP256();
        context.Devices.ForceAddFailure = DevicesError.KeyAlreadyUsed;

        var result = await context.TryBindAsync(account, sessionId, key);

        // Гонка двух привязок с одним ключом: хранилище отказало внутри транзакции, устройство не записано.
        Assert.Equal(DevicesError.KeyAlreadyUsed, result.Error);
        Assert.Empty(context.Devices.Devices);
        Assert.Equal(["begin", "devices.add", "rollback"], context.UnitOfWork.Operations);
    }

    [Fact]
    public async Task Bind_StoreReportsIdentifierCollision_ConcurrencyConflict()
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var (sessionId, _) = await context.SignInUserAsync("Player");
        using var key = DeviceTestKey.CreateP256();
        context.Devices.ForceAddFailure = DevicesError.ConcurrencyConflict;

        var result = await context.TryBindAsync(account, sessionId, key);

        Assert.Equal(DevicesError.ConcurrencyConflict, result.Error);
        Assert.Empty(context.Devices.Devices);
    }

    [Theory]
    [InlineData("nistP384")]
    [InlineData("nistP521")]
    public async Task Bind_OtherCurveKey_InvalidPublicKey(string curveName)
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var (sessionId, _) = await context.SignInUserAsync("Player");
        using var key = DeviceTestKey.Create(ECCurve.CreateFromFriendlyName(curveName));

        var result = await context.TryBindAsync(account, sessionId, key);

        Assert.Equal(DevicesError.InvalidPublicKey, result.Error);
        Assert.Empty(context.Devices.Devices);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(16)]
    [InlineData(DevicePublicKey.MaxSpkiLength + 1)]
    public async Task Bind_MalformedKey_InvalidPublicKey(int length)
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var (sessionId, _) = await context.SignInUserAsync("Player");

        var result = await context.Services.Binding.BindAsync(account.Id, sessionId, new byte[length], null, CancellationToken.None);

        Assert.Equal(DevicesError.InvalidPublicKey, result.Error);
        Assert.Empty(context.Devices.Devices);
    }

    [Theory]
    [InlineData("123456789012345678901234567890123")]
    [InlineData("метка\nс переносом")]
    [InlineData("метка\u0000с нулём")]
    public async Task Bind_InvalidLabel_LabelTooLong(string label)
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var (sessionId, _) = await context.SignInUserAsync("Player");
        using var key = DeviceTestKey.CreateP256();

        var result = await context.TryBindAsync(account, sessionId, key, label);

        Assert.Equal(DevicesError.LabelTooLong, result.Error);
        Assert.Empty(context.Devices.Devices);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("12345678901234567890123456789012", "12345678901234567890123456789012")]
    [InlineData("Гостиная", "Гостиная")]
    public async Task Bind_AcceptedLabel_IsStored(string? label, string stored)
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var (sessionId, _) = await context.SignInUserAsync("Player");
        using var key = DeviceTestKey.CreateP256();

        var device = await context.BindAsync(account, sessionId, key, label);

        Assert.Equal(stored, device.Label.Value);
        Assert.Equal(string.IsNullOrEmpty(label), device.Label.IsEmpty);
    }

    [Fact]
    public async Task Bind_DeviceIdComesFromGeneratorAndSkipsTaken()
    {
        var secrets = new SequentialSecretGenerator();
        var context = DevicesTestContext.Create(secrets: secrets);
        using var key = DeviceTestKey.CreateP256();
        using var takenKey = DeviceTestKey.CreateP256();
        var account = await context.RegisterAsync("Player");
        var (sessionId, _) = await context.SignInUserAsync("Player");

        // Регистрация и вход заняли числа 1 и 2; число 3 заранее занято устройством, которое добавлено в хранилище напрямую.
        Assert.Equal(3ul, secrets.NextNumber);
        var taken = Device.Create(new DeviceId(3), account.Id, DevicePublicKey.FromStoredSpki(takenKey.PublicKeySpki), default, context.Clock.UtcNow);
        await AddDirectlyAsync(context, taken);

        var device = await context.BindAsync(account, sessionId, key);

        Assert.Equal(new DeviceId(4), device.Id);
        Assert.Equal(5ul, secrets.NextNumber);
    }

    private static async Task AddDirectlyAsync(DevicesTestContext context, Device device)
    {
        await context.UnitOfWork.BeginAsync(CancellationToken.None);
        Assert.Null(await context.Devices.TryAddAsync(device, 8, CancellationToken.None));
        await context.UnitOfWork.CommitAsync(CancellationToken.None);
        context.UnitOfWork.Clear();
    }
}
