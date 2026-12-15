using System.Security.Cryptography;
using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.UnitTests.Support.Devices;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Сценарий выдачи вызова: по ключу находится действующее устройство, вызов одноразовый,
/// сроком из настроек (2 минуты по документу), неизвестное и отозванное устройство дают
/// вызывающему одну ошибку.
/// </summary>
public class DevicesChallengeTests
{
    [Fact]
    public async Task Create_IssuesChallengeForActiveDevice()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);

        var result = await context.Services.Challenge.CreateAsync(key.PublicKeySpki, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var challenge = result.Value;
        Assert.False(challenge.Id == 0);
        Assert.Equal(device.Id, challenge.DeviceId);
        Assert.Equal(DeviceChallenge.NonceSize, challenge.Nonce.Length);
        Assert.Equal(context.Clock.UtcNow.AddMinutes(2), challenge.ExpiresAt);
        Assert.False(challenge.IsConsumed);
        var stored = await context.Challenges.FindAsync(challenge.Id, CancellationToken.None);
        Assert.Equal(challenge.Nonce.ToArray(), stored!.Nonce.ToArray());
        var audit = Assert.Single(context.Audit.Events, e => e.Kind == DeviceAuditKind.ChallengeIssued);
        Assert.Equal(device.Id, audit.DeviceId);
        Assert.Equal(device.OwnerId, audit.AccountId);
        Assert.Equal(challenge.Id, audit.ChallengeId);
    }

    [Fact]
    public async Task Create_UsesConfiguredLifetime()
    {
        var context = DevicesTestContext.Create(new DevicesOptions { ChallengeLifetime = TimeSpan.FromSeconds(30) });
        using var key = DeviceTestKey.CreateP256();
        await context.BindNewDeviceAsync("Player", key);

        var challenge = await context.CreateChallengeAsync(key);

        Assert.Equal(context.Clock.UtcNow.AddSeconds(30), challenge.ExpiresAt);
    }

    [Fact]
    public async Task Create_ChallengesAreIndependent()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        await context.BindNewDeviceAsync("Player", key);

        var first = await context.CreateChallengeAsync(key);
        var second = await context.CreateChallengeAsync(key);

        Assert.NotEqual(first.Id, second.Id);
        Assert.False(first.Nonce.Span.SequenceEqual(second.Nonce.Span));
        Assert.Equal(2, context.Challenges.Count);
    }

    [Fact]
    public async Task Create_UnknownKey_DeviceUnknown()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();

        var result = await context.Services.Challenge.CreateAsync(key.PublicKeySpki, CancellationToken.None);

        Assert.Equal(DevicesError.DeviceUnknown, result.Error);
        Assert.Equal(0, context.Challenges.Count);
        var audit = Assert.Single(context.Audit.Events);
        Assert.Equal(DeviceAuditKind.ChallengeRejected, audit.Kind);
        Assert.Equal(DevicesError.DeviceUnknown, audit.Error);
        Assert.Null(audit.DeviceId);
        Assert.Null(audit.AccountId);
    }

    [Fact]
    public async Task Create_RevokedKey_SameErrorAsUnknownKey()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        using var unknownKey = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);
        await context.RevokeAsync(device);
        var unknown = await context.Services.Challenge.CreateAsync(unknownKey.PublicKeySpki, CancellationToken.None);

        var revoked = await context.Services.Challenge.CreateAsync(key.PublicKeySpki, CancellationToken.None);

        // Вызывающему неизвестное и отозванное устройство неразличимы.
        Assert.Equal(unknown.Error, revoked.Error);
        Assert.Equal(DevicesError.DeviceUnknown, revoked.Error);
        Assert.Equal(unknown.ToString(), revoked.ToString());
        Assert.Equal(0, context.Challenges.Count);

        // Аудит различает причины.
        var rejections = context.Audit.Events.Where(e => e.Kind == DeviceAuditKind.ChallengeRejected).ToList();
        Assert.Equal(2, rejections.Count);
        Assert.Equal(DevicesError.DeviceUnknown, rejections[0].Error);
        Assert.Equal(DevicesError.DeviceRevoked, rejections[1].Error);
        Assert.Equal(device.Id, rejections[1].DeviceId);
        Assert.Equal(device.OwnerId, rejections[1].AccountId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(64)]
    [InlineData(DevicePublicKey.MaxSpkiLength + 1)]
    public async Task Create_MalformedKey_DeviceUnknown(int length)
    {
        var context = DevicesTestContext.Create();

        var result = await context.Services.Challenge.CreateAsync(new byte[length], CancellationToken.None);

        Assert.Equal(DevicesError.DeviceUnknown, result.Error);
        Assert.Equal(0, context.Challenges.Count);
    }

    [Fact]
    public async Task Create_KeyOfOtherCurve_DeviceUnknown()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.Create(ECCurve.NamedCurves.nistP384);

        var result = await context.Services.Challenge.CreateAsync(key.PublicKeySpki, CancellationToken.None);

        Assert.Equal(DevicesError.DeviceUnknown, result.Error);
    }

    [Fact]
    public async Task Create_ChallengeIdComesFromGeneratorAndSkipsTaken()
    {
        var secrets = new SequentialSecretGenerator();
        var context = DevicesTestContext.Create(secrets: secrets);
        using var key = DeviceTestKey.CreateP256();
        var device = await context.BindNewDeviceAsync("Player", key);

        // Регистрация, вход и привязка заняли числа 1-3; число 4 занято вызовом, сохранённым напрямую.
        Assert.Equal(4ul, secrets.NextNumber);
        var now = context.Clock.UtcNow;
        await context.Challenges.SaveAsync(new DeviceChallenge(4, device.Id, new byte[32], now.AddMinutes(2), null), CancellationToken.None);

        var challenge = await context.CreateChallengeAsync(key);

        Assert.Equal(5ul, challenge.Id);
        Assert.Equal(6ul, secrets.NextNumber);
    }

    [Fact]
    public async Task Create_NonceComesFromGenerator()
    {
        var secrets = new SequentialSecretGenerator();
        var context = DevicesTestContext.Create(secrets: secrets);
        using var key = DeviceTestKey.CreateP256();
        await context.BindNewDeviceAsync("Player", key);
        secrets.ByteRequestSizes.Clear();

        await context.CreateChallengeAsync(key);

        Assert.Equal([DeviceChallenge.NonceSize], secrets.ByteRequestSizes);
    }

    [Fact]
    public async Task Create_Cancelled_Throws()
    {
        var context = DevicesTestContext.Create();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => context.Services.Challenge.CreateAsync(new byte[91], cancellation.Token));
        Assert.Empty(context.Audit.Events);
    }

    [Fact]
    public async Task Store_DeleteExpired_RemovesExpiredOnly()
    {
        var context = DevicesTestContext.Create();
        using var key = DeviceTestKey.CreateP256();
        await context.BindNewDeviceAsync("Player", key);
        var first = await context.CreateChallengeAsync(key);
        context.Clock.Advance(TimeSpan.FromMinutes(1));
        var second = await context.CreateChallengeAsync(key);
        context.Clock.Advance(TimeSpan.FromMinutes(1));

        var deleted = await context.Challenges.DeleteExpiredAsync(context.Clock.UtcNow, CancellationToken.None);

        // Первый истёк ровно сейчас, второй жив ещё минуту.
        Assert.Equal(1, deleted);
        Assert.Null(await context.Challenges.FindAsync(first.Id, CancellationToken.None));
        Assert.NotNull(await context.Challenges.FindAsync(second.Id, CancellationToken.None));
    }
}
