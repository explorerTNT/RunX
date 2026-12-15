using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.Identity.Domain;
using RunX.UnitTests.Support.Devices;

namespace RunX.UnitTests;

/// <summary>
/// Вход по ключу, когда устройство или аккаунт недоступны: отозванное или исчезнувшее
/// устройство, отключённый или удалённый аккаунт, отказ выдачи сессий со стороны Identity,
/// отзыв устройства конкурентно с входом. Вызывающий получает общую ошибку, сессия не выдаётся.
/// </summary>
public class DevicesSignInAvailabilityTests
{
    [Fact]
    public async Task SignIn_RevokedDevice_GenericErrorAndNoSession()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);
        var challenge = await context.CreateChallengeAsync(key);
        await context.RevokeAsync(device);

        var result = await context.SignInByDeviceAsync(challenge, key);

        Assert.Equal(DevicesError.DeviceUnknown, result.Error);
        Assert.Equal(0, context.DeviceSessionCount);
        var audit = context.Audit.Events.Last();
        Assert.Equal(DeviceAuditKind.SignInRejected, audit.Kind);
        Assert.Equal(DevicesError.DeviceRevoked, audit.Error);
        Assert.Equal(device.Id, audit.DeviceId);
    }

    [Fact]
    public async Task SignIn_DeviceMissingAfterChallenge_NoSession()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);
        var challenge = await context.CreateChallengeAsync(key);
        context.Devices.Remove(device.Id);

        var result = await context.SignInByDeviceAsync(challenge, key);

        // Записи устройства нет: вход отклоняется без исключений, сессия не выдаётся.
        Assert.Equal(DevicesError.DeviceUnknown, result.Error);
        Assert.Equal(0, context.DeviceSessionCount);
        var audit = context.Audit.Events.Last();
        Assert.Equal(DeviceAuditKind.SignInRejected, audit.Kind);
        Assert.Equal(DevicesError.DeviceUnknown, audit.Error);
        Assert.Equal(device.Id, audit.DeviceId);
        Assert.Null(audit.AccountId);
    }

    [Fact]
    public async Task SignIn_AccountDisabled_GenericErrorAndNoSession()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);
        var challenge = await context.CreateChallengeAsync(key);
        await context.Identity.Services.AccountStatus.DisableAsync(device.OwnerId, CancellationToken.None);

        var result = await context.SignInByDeviceAsync(challenge, key);

        Assert.Equal(DevicesError.DeviceUnknown, result.Error);
        Assert.Equal(0, context.DeviceSessionCount);
        var audit = context.Audit.Events.Last();
        Assert.Equal(DeviceAuditKind.SignInRejected, audit.Kind);
        Assert.Equal(DevicesError.DeviceUnknown, audit.Error);
        Assert.Equal(device.Id, audit.DeviceId);
        Assert.Equal(device.OwnerId, audit.AccountId);
    }

    [Fact]
    public async Task SignIn_AccountDeleted_GenericErrorAndNoSession()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);
        var challenge = await context.CreateChallengeAsync(key);
        await context.Identity.Services.AccountStatus.DeleteAsync(device.OwnerId, CancellationToken.None);

        var result = await context.SignInByDeviceAsync(challenge, key);

        Assert.Equal(DevicesError.DeviceUnknown, result.Error);
        Assert.Equal(0, context.DeviceSessionCount);
    }

    [Theory]
    [InlineData(IdentityError.AccountDisabled)]
    [InlineData(IdentityError.AccountDeleted)]
    public async Task SignIn_IssuerRejectsAfterDirectoryPassed_NoSessionAndReasonInAudit(IdentityError identityError)
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        await context.BindNewDeviceAsync("Player", key);
        var challenge = await context.CreateChallengeAsync(key);
        var issuer = new ThrowingSessionIssuer(identityError);
        context.RebuildServices(accountDirectory: new StubAccountDirectory(), sessionIssuer: issuer);

        var result = await context.SignInByDeviceAsync(challenge, key);

        // Исключение Identity превращается в ошибку домена, а не уходит вызывающему.
        Assert.Equal(DevicesError.DeviceUnknown, result.Error);
        Assert.Equal(1, issuer.IssueCalls);
        Assert.DoesNotContain(context.Identity.Sessions.Sessions, session => session.Kind == SessionKind.Device);
        var audit = context.Audit.Events.Last();
        Assert.Equal(DeviceAuditKind.SignInRejected, audit.Kind);
        Assert.Equal(DevicesError.DeviceUnknown, audit.Error);
        Assert.Equal(identityError, audit.IdentityError);
    }

    [Fact]
    public async Task SignIn_DeviceRevokedConcurrently_IssuedSessionIsRetired()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);
        var challenge = await context.CreateChallengeAsync(key);
        var sessionsBefore = context.Identity.Sessions.Sessions.Count;
        context.Devices.AfterUpdateActivity = () =>
            context.Devices.RevokeAsync(device.Id, context.Clock.UtcNow, CancellationToken.None).GetAwaiter().GetResult();

        var result = await context.SignInByDeviceAsync(challenge, key);

        // Устройство отозвали между чтением и выдачей: вход отклонён, выданная сессия отозвана сразу.
        Assert.Equal(DevicesError.DeviceUnknown, result.Error);
        var issued = Assert.Single(context.Identity.Sessions.Sessions.Skip(sessionsBefore));
        Assert.Equal(SessionKind.Device, issued.Kind);
        Assert.True(issued.IsRevoked);
        var audit = context.Audit.Events.Last();
        Assert.Equal(DevicesError.DeviceRevoked, audit.Error);
    }

    [Fact]
    public async Task SignIn_OnlyDeviceSessionIsRecordedForDevice()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);

        await context.SignInByDeviceAsync(await context.CreateChallengeAsync(key), key);
        await context.SignInByDeviceAsync(await context.CreateChallengeAsync(key), key);

        // Каждая выданная сессия запомнена за устройством в порядке выдачи: отзыв найдёт их все.
        var recorded = await context.DeviceSessions.ListAsync(device.Id, CancellationToken.None);
        var deviceSessions = context.Identity.Sessions.Sessions.Where(session => session.Kind == SessionKind.Device).Select(session => session.Id).ToList();
        Assert.Equal(2, recorded.Count);
        Assert.Equal(deviceSessions, recorded);
    }
}
