using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.Devices;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Сценарий отзыва: устройство отзывается, все его сессии отзываются, сессии других
/// устройств и вход по паролю не затрагиваются, чужое устройство неотличимо от неизвестного.
/// </summary>
public class DevicesRevocationTests
{
    [Fact]
    public async Task Revoke_MarksDeviceAndRevokesItsSessionsOnly()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var account = await context.RegisterAsync("Player");
        var (userSessionId, userToken) = await context.SignInUserAsync("Player");
        var device = await context.BindAsync(account, userSessionId, key);
        var first = (await context.SignInByDeviceAsync(await context.CreateChallengeAsync(key), key)).Value;
        var second = (await context.SignInByDeviceAsync(await context.CreateChallengeAsync(key), key)).Value;
        using var otherKey = DeviceTestKey.CreateP256();
        await context.BindNewDeviceAsync("Other", otherKey);
        var other = (await context.SignInByDeviceAsync(await context.CreateChallengeAsync(otherKey), otherKey)).Value;
        context.Clock.Advance(TimeSpan.FromMinutes(10));
        var validator = context.Identity.Services.TokenValidator;

        var result = await context.Services.Revocation.RevokeAsync(account.Id, device.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsRevoked);
        Assert.Equal(context.Clock.UtcNow, result.Value.RevokedAt);
        Assert.True(context.Devices.Devices[0].IsRevoked);

        // Обе сессии устройства отозваны; вход по паролю и сессия другого устройства действуют.
        Assert.Equal(IdentityError.SessionRevoked, (await validator.ValidateAsync(first.Session.Token, CancellationToken.None)).Error);
        Assert.Equal(IdentityError.SessionRevoked, (await validator.ValidateAsync(second.Session.Token, CancellationToken.None)).Error);
        Assert.True((await validator.ValidateAsync(userToken, CancellationToken.None)).IsSuccess);
        Assert.True((await validator.ValidateAsync(other.Session.Token, CancellationToken.None)).IsSuccess);
        Assert.All(
            context.Identity.Sessions.Sessions.Where(session => session.Kind == SessionKind.Device && session.AccountId == account.Id),
            session => Assert.Equal(context.Clock.UtcNow, session.RevokedAt));

        var audit = Assert.Single(context.Audit.Events, e => e.Kind == DeviceAuditKind.DeviceRevoked);
        Assert.Equal(device.Id, audit.DeviceId);
        Assert.Equal(account.Id, audit.AccountId);
        Assert.Equal(2, audit.RevokedSessionCount);
        Assert.Null(audit.Error);

        // Отзыв каждой сессии записан и в аудит Identity.
        Assert.Equal(2, context.Identity.Audit.Events.Count(e => e.Kind == IdentityAuditKind.SessionRevoked && e.Error is null));
    }

    [Fact]
    public async Task Revoke_DeviceWithoutSessions_Succeeds()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);

        var result = await context.Services.Revocation.RevokeAsync(device.OwnerId, device.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, Assert.Single(context.Audit.Events, e => e.Kind == DeviceAuditKind.DeviceRevoked).RevokedSessionCount);
    }

    [Fact]
    public async Task Revoke_UnknownDevice_DeviceUnknown()
    {
        var context = DevicesTestContext.Create();
        var account = await context.RegisterAsync("Player");

        var result = await context.Services.Revocation.RevokeAsync(account.Id, new DeviceId(424242), CancellationToken.None);

        Assert.Equal(DevicesError.DeviceUnknown, result.Error);
        var audit = Assert.Single(context.Audit.Events);
        Assert.Equal(DeviceAuditKind.RevocationRejected, audit.Kind);
        Assert.Equal(DevicesError.DeviceUnknown, audit.Error);
        Assert.Equal(new DeviceId(424242), audit.DeviceId);
    }

    [Fact]
    public async Task Revoke_DeviceOfAnotherOwner_DeviceUnknownAndUntouched()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);
        var alice = await context.RegisterAsync("Alice");
        var (_, aliceToken) = await context.SignInUserAsync("Alice");
        await context.SignInByDeviceAsync(await context.CreateChallengeAsync(key), key);

        var result = await context.Services.Revocation.RevokeAsync(alice.Id, device.Id, CancellationToken.None);

        // Чужое устройство неотличимо от неизвестного: оно не отозвано, его сессии действуют.
        Assert.Equal(DevicesError.DeviceUnknown, result.Error);
        Assert.False(context.Devices.Devices[0].IsRevoked);
        Assert.NotEqual(alice.Id, context.Devices.Devices[0].OwnerId);
        Assert.DoesNotContain(context.Identity.Sessions.Sessions, session => session.Kind == SessionKind.Device && session.IsRevoked);
        Assert.True((await context.Identity.Services.TokenValidator.ValidateAsync(aliceToken, CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task Revoke_Twice_DeviceRevoked()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);

        await context.RevokeAsync(device);
        var second = await context.Services.Revocation.RevokeAsync(device.OwnerId, device.Id, CancellationToken.None);

        Assert.Equal(DevicesError.DeviceRevoked, second.Error);
        var audit = context.Audit.Events.Last();
        Assert.Equal(DeviceAuditKind.RevocationRejected, audit.Kind);
        Assert.Equal(DevicesError.DeviceRevoked, audit.Error);
    }

    [Fact]
    public async Task Revoke_ConcurrentRevoke_DeviceRevoked()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);
        context.Devices.RejectNextRevoke = true;

        // Хранилище отказало: устройство отозвали конкурентно между чтением и отзывом.
        var result = await context.Services.Revocation.RevokeAsync(device.OwnerId, device.Id, CancellationToken.None);

        Assert.Equal(DevicesError.DeviceRevoked, result.Error);
    }

    [Fact]
    public async Task Revoke_RevokedDevice_CannotChallengeOrSignIn()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);
        var challenge = await context.CreateChallengeAsync(key);
        await context.RevokeAsync(device);

        var newChallenge = await context.Services.Challenge.CreateAsync(key.PublicKeySpki, CancellationToken.None);
        var signIn = await context.SignInByDeviceAsync(challenge, key);

        Assert.Equal(DevicesError.DeviceUnknown, newChallenge.Error);
        Assert.Equal(DevicesError.DeviceUnknown, signIn.Error);
    }

    [Fact]
    public async Task Revoke_Cancelled_Throws()
    {
        var context = DevicesTestContext.Create();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => context.Services.Revocation.RevokeAsync(new AccountId(1), new DeviceId(1), cancellation.Token));
        Assert.Empty(context.Audit.Events);
    }
}
