using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.Identity.Domain;
using RunX.UnitTests.Support.Devices;

namespace RunX.UnitTests;

/// <summary>
/// Сценарий входа по ключу: подпись ECDSA P-256 в DER по сообщению (префикс, затем байты
/// вызова); после проверки вызов гасится, создаётся сессия вида Device, обновляется
/// активность устройства; вызов одноразовый и сроком 2 минуты.
/// </summary>
public class DevicesSignInTests
{
    [Fact]
    public async Task SignIn_ValidSignature_IssuesDeviceSession()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);
        var challenge = await context.CreateChallengeAsync(key);

        // Внутри срока вызова: активность устройства должна обновиться на это время.
        context.Clock.Advance(TimeSpan.FromMinutes(1));

        var result = await context.SignInByDeviceAsync(challenge, key);

        Assert.True(result.IsSuccess);
        var issued = result.Value;
        Assert.Equal(device.Id, issued.Device.Id);
        Assert.Equal(context.Clock.UtcNow, issued.Device.LastActivityAt);
        Assert.Equal(SessionKind.Device, issued.Session.Kind);
        Assert.Equal(device.OwnerId, issued.Session.AccountId);
        Assert.StartsWith("d.", issued.Session.Token);
        Assert.Equal(context.Clock.UtcNow.AddDays(30), issued.Session.ExpiresAt);

        // Сессия вида Device действительна и записана в Identity.
        var validated = await context.Identity.Services.TokenValidator.ValidateAsync(issued.Session.Token, CancellationToken.None);
        Assert.True(validated.IsSuccess);
        Assert.Equal(SessionKind.Device, validated.Value.Session.Kind);
        Assert.Equal(issued.Session.SessionId, validated.Value.Session.Id);

        // Вызов погашен, сессия запомнена за устройством, активность обновлена.
        var stored = await context.Challenges.FindAsync(challenge.Id, CancellationToken.None);
        Assert.True(stored!.IsConsumed);
        Assert.Equal(context.Clock.UtcNow, stored.ConsumedAt);
        Assert.Equal([issued.Session.SessionId], await context.DeviceSessions.ListAsync(device.Id, CancellationToken.None));
        Assert.Equal(context.Clock.UtcNow, context.Devices.Devices[0].LastActivityAt);

        var audit = Assert.Single(context.Audit.Events, e => e.Kind == DeviceAuditKind.SignInSucceeded);
        Assert.Equal(device.Id, audit.DeviceId);
        Assert.Equal(device.OwnerId, audit.AccountId);
        Assert.Equal(issued.Session.SessionId, audit.SessionId);
        Assert.Null(audit.Error);
    }

    [Fact]
    public async Task SignIn_WrongKey_InvalidSignature()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        using var otherKey = DeviceTestKey.CreateP256();
        await context.BindNewDeviceAsync("Player", key);
        var challenge = await context.CreateChallengeAsync(key);

        var result = await context.SignInByDeviceAsync(challenge, otherKey);

        Assert.Equal(DevicesError.InvalidSignature, result.Error);
        Assert.Equal(0, context.DeviceSessionCount);
        var audit = Assert.Single(context.Audit.Events, e => e.Kind == DeviceAuditKind.SignInRejected);
        Assert.Equal(DevicesError.InvalidSignature, audit.Error);
        Assert.Equal(challenge.Id, audit.ChallengeId);
    }

    [Theory]
    [InlineData("other-nonce")]
    [InlineData("other-prefix")]
    [InlineData("nonce-only")]
    [InlineData("prefix-only")]
    public async Task SignIn_SignatureOverOtherMessage_InvalidSignature(string variant)
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        await context.BindNewDeviceAsync("Player", key);
        var challenge = await context.CreateChallengeAsync(key);
        var nonce = challenge.Nonce.ToArray();
        var prefix = "RunX-Device-SignIn-v1"u8.ToArray();
        byte[] message = variant switch
        {
            "other-nonce" => [.. prefix, .. new byte[32]],
            "other-prefix" => [.. "RunX-Device-SignIn-v2"u8.ToArray(), .. nonce],
            "nonce-only" => nonce,
            _ => prefix,
        };

        var result = await context.Services.SignIn.SignInAsync(challenge.Id, key.Sign(message), CancellationToken.None);

        // Подпись обязана покрывать префикс и байты вызова целиком.
        Assert.Equal(DevicesError.InvalidSignature, result.Error);
        Assert.Equal(0, context.DeviceSessionCount);
    }

    [Fact]
    public async Task SignIn_LastSecondOfChallenge_IsAccepted()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        await context.BindNewDeviceAsync("Player", key);
        var challenge = await context.CreateChallengeAsync(key);
        context.Clock.Advance(TimeSpan.FromMinutes(2).Add(TimeSpan.FromTicks(-1)));

        var result = await context.SignInByDeviceAsync(challenge, key);

        Assert.True(result.IsSuccess, $"Вход не прошёл: {result.Error}.");
    }

    [Fact]
    public async Task SignIn_ExpiredChallenge_ChallengeExpired()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        await context.BindNewDeviceAsync("Player", key);
        var challenge = await context.CreateChallengeAsync(key);
        context.Clock.Advance(TimeSpan.FromMinutes(2));

        var result = await context.SignInByDeviceAsync(challenge, key);

        Assert.Equal(DevicesError.ChallengeExpired, result.Error);
        Assert.Equal(0, context.DeviceSessionCount);
        var stored = await context.Challenges.FindAsync(challenge.Id, CancellationToken.None);
        Assert.False(stored!.IsConsumed);
        var audit = Assert.Single(context.Audit.Events, e => e.Kind == DeviceAuditKind.SignInRejected);
        Assert.Equal(DevicesError.ChallengeExpired, audit.Error);
        Assert.Equal(challenge.Id, audit.ChallengeId);
    }

    [Fact]
    public async Task SignIn_UnknownChallenge_ChallengeUnknown()
    {
        var context = DevicesTestContext.Create();

        var result = await context.Services.SignIn.SignInAsync(424242, new byte[70], CancellationToken.None);

        Assert.Equal(DevicesError.ChallengeUnknown, result.Error);
        var audit = Assert.Single(context.Audit.Events);
        Assert.Equal(DeviceAuditKind.SignInRejected, audit.Kind);
        Assert.Equal(DevicesError.ChallengeUnknown, audit.Error);
        Assert.Null(audit.DeviceId);
    }

    [Fact]
    public async Task SignIn_ZeroChallengeId_ChallengeUnknown()
    {
        var context = DevicesTestContext.Create();

        var result = await context.Services.SignIn.SignInAsync(0, new byte[70], CancellationToken.None);

        Assert.Equal(DevicesError.ChallengeUnknown, result.Error);
    }

    [Fact]
    public async Task SignIn_ReusedChallenge_ChallengeUsed()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        await context.BindNewDeviceAsync("Player", key);
        var challenge = await context.CreateChallengeAsync(key);
        var first = await context.SignInByDeviceAsync(challenge, key);
        Assert.True(first.IsSuccess, $"Первый вход не прошёл: {first.Error}.");

        var second = await context.SignInByDeviceAsync(challenge, key);

        // Вызов одноразовый: повторный вход тем же вызовом не создаёт сессию.
        Assert.Equal(DevicesError.ChallengeUsed, second.Error);
        Assert.Equal(1, context.DeviceSessionCount);
        var audit = context.Audit.Events.Last();
        Assert.Equal(DeviceAuditKind.SignInRejected, audit.Kind);
        Assert.Equal(DevicesError.ChallengeUsed, audit.Error);
    }

    [Fact]
    public async Task SignIn_FailedAttemptBurnsChallenge()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        await context.BindNewDeviceAsync("Player", key);
        var challenge = await context.CreateChallengeAsync(key);
        var garbage = await context.Services.SignIn.SignInAsync(challenge.Id, new byte[70], CancellationToken.None);
        Assert.Equal(DevicesError.InvalidSignature, garbage.Error);

        var retry = await context.SignInByDeviceAsync(challenge, key);

        // Неудачная попытка тоже расходует вызов: подпись по одному вызову не подбирается.
        Assert.Equal(DevicesError.ChallengeUsed, retry.Error);
        Assert.Equal(0, context.DeviceSessionCount);
    }

    [Fact]
    public async Task SignIn_Cancelled_Throws()
    {
        var context = DevicesTestContext.Create();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => context.Services.SignIn.SignInAsync(1, new byte[70], cancellation.Token));
        Assert.Empty(context.Audit.Events);
    }
}
