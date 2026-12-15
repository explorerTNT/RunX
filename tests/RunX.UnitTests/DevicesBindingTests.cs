using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.Identity.Domain;
using RunX.UnitTests.Support.Devices;

namespace RunX.UnitTests;

/// <summary>
/// Сценарий привязки: действующая сессия входа по паролю и запись устройства одной
/// транзакцией с проверкой лимита.
/// </summary>
public class DevicesBindingTests
{
    [Fact]
    public async Task Bind_CreatesDeviceInOneTransaction()
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var (sessionId, _) = await context.SignInUserAsync("Player");
        using var key = DeviceTestKey.CreateP256();
        context.UnitOfWork.Clear();

        var result = await context.Services.Binding.BindAsync(account.Id, sessionId, key.PublicKeySpki, "Гостиная", CancellationToken.None);

        Assert.True(result.IsSuccess);
        var device = result.Value;
        Assert.False(device.Id.IsNone);
        Assert.Equal(account.Id, device.OwnerId);
        Assert.Equal(key.PublicKeySpki, device.PublicKey.Spki.ToArray());
        Assert.Equal("Гостиная", device.Label.Value);
        Assert.Equal(context.Clock.UtcNow, device.CreatedAt);
        Assert.Equal(context.Clock.UtcNow, device.LastActivityAt);
        Assert.Null(device.RevokedAt);

        var stored = Assert.Single(context.Devices.Devices);
        Assert.Equal(device, stored);

        // Запись прошла между открытием и подтверждением одной транзакции.
        Assert.Equal(["begin", "devices.add", "commit"], context.UnitOfWork.Operations);
        Assert.False(context.UnitOfWork.IsOpen);

        var audit = Assert.Single(context.Audit.Events);
        Assert.Equal(DeviceAuditKind.DeviceBound, audit.Kind);
        Assert.Equal(device.Id, audit.DeviceId);
        Assert.Equal(account.Id, audit.AccountId);
        Assert.Null(audit.Error);
    }

    [Fact]
    public async Task Bind_WithoutSession_SessionRequiredWithoutDirectoryLookup()
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        using var key = DeviceTestKey.CreateP256();

        var result = await context.TryBindAsync(account, 0, key);

        Assert.Equal(DevicesError.SessionRequired, result.Error);
        Assert.Equal(0, context.SessionDirectory.FindCalls);
        Assert.Empty(context.Devices.Devices);
        var audit = Assert.Single(context.Audit.Events);
        Assert.Equal(DeviceAuditKind.BindingRejected, audit.Kind);
        Assert.Equal(DevicesError.SessionRequired, audit.Error);
        Assert.Equal(account.Id, audit.AccountId);
    }

    [Fact]
    public async Task Bind_UnknownSession_SessionRequired()
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        using var key = DeviceTestKey.CreateP256();

        var result = await context.TryBindAsync(account, 424242, key);

        Assert.Equal(DevicesError.SessionRequired, result.Error);
        Assert.Empty(context.Devices.Devices);
    }

    [Fact]
    public async Task Bind_RevokedSession_SessionRequired()
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var (sessionId, _) = await context.SignInUserAsync("Player");
        await context.Identity.Services.SessionRevocation.RevokeAsync(account.Id, sessionId, CancellationToken.None);
        using var key = DeviceTestKey.CreateP256();

        var result = await context.TryBindAsync(account, sessionId, key);

        Assert.Equal(DevicesError.SessionRequired, result.Error);
        Assert.Empty(context.Devices.Devices);
    }

    [Fact]
    public async Task Bind_ExpiredSession_SessionRequired()
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var (sessionId, _) = await context.SignInUserAsync("Player");
        context.Clock.Advance(TimeSpan.FromDays(31));
        using var key = DeviceTestKey.CreateP256();

        var result = await context.TryBindAsync(account, sessionId, key);

        Assert.Equal(DevicesError.SessionRequired, result.Error);
    }

    [Fact]
    public async Task Bind_DeviceSession_SessionRequired()
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var deviceSession = await context.Identity.Services.SessionIssuer.IssueAsync(account.Id, SessionKind.Device, CancellationToken.None);
        using var key = DeviceTestKey.CreateP256();

        var result = await context.TryBindAsync(account, deviceSession.SessionId, key);

        // Сессия устройства не даёт привязывать другие устройства: только вход по паролю.
        Assert.Equal(DevicesError.SessionRequired, result.Error);
        Assert.Empty(context.Devices.Devices);
    }

    [Fact]
    public async Task Bind_SessionOfAnotherAccount_SessionRequired()
    {
        var context = DevicesTestContext.Create();
        var alice = await context.RegisterAsync("Alice");
        await context.RegisterAsync("Bob");
        var (bobSession, _) = await context.SignInUserAsync("Bob");
        using var key = DeviceTestKey.CreateP256();

        var result = await context.TryBindAsync(alice, bobSession, key);

        Assert.Equal(DevicesError.SessionRequired, result.Error);
        Assert.Empty(context.Devices.Devices);
    }

    [Fact]
    public async Task Bind_RejectionsAreAuditedWithoutStartingTransaction()
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        using var key = DeviceTestKey.CreateP256();

        await context.TryBindAsync(account, 0, key);
        await context.TryBindAsync(account, 424242, key);

        Assert.Equal(2, context.Audit.Events.Count(audit => audit.Kind == DeviceAuditKind.BindingRejected));
        Assert.Empty(context.UnitOfWork.Operations);
    }

    [Fact]
    public async Task Bind_StoreFailsOnCommit_ExceptionPropagatesAndTransactionRolledBack()
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var (sessionId, _) = await context.SignInUserAsync("Player");
        using var key = DeviceTestKey.CreateP256();
        context.UnitOfWork.FailOnCommit = true;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Services.Binding.BindAsync(account.Id, sessionId, key.PublicKeySpki, null, CancellationToken.None));

        Assert.Equal(["begin", "devices.add", "commit", "rollback"], context.UnitOfWork.Operations);
        Assert.False(context.UnitOfWork.IsOpen);
        Assert.Empty(context.Audit.Events);
    }

    [Fact]
    public async Task Bind_Cancelled_Throws()
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => context.Services.Binding.BindAsync(account.Id, 1, new byte[91], null, cancellation.Token));
        Assert.Empty(context.Devices.Devices);
        Assert.Empty(context.Audit.Events);
    }
}
