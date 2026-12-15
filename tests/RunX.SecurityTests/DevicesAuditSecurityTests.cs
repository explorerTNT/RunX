using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.SecurityTests.Support.Devices;
using static RunX.SecurityTests.DevicesSecurityTestSupport;

namespace RunX.SecurityTests;

/// <summary>
/// Аудит и диагностика не получают секретов: событие аудита не имеет свободных текстовых полей,
/// ни одно событие обоих модулей не содержит байтов вызова, подписей, ключей и токенов,
/// а ToString объектов с ними секрет не раскрывает. Неизвестное и отозванное устройство
/// для вызывающего неразличимы, неудачный вход не создаёт сессий.
/// </summary>
public class DevicesAuditSecurityTests
{
    [Fact]
    public void AuditEvent_HasNoFreeTextFields()
    {
        var stringProperties = typeof(DeviceAuditEvent).GetProperties()
            .Where(property => property.PropertyType == typeof(string))
            .ToList();

        Assert.Empty(stringProperties);
        Assert.DoesNotContain(typeof(DeviceAuditEvent).GetProperties(), property => property.PropertyType == typeof(byte[]));
    }

    [Fact]
    public async Task Audit_NeverReceivesNonceSignatureKeyOrToken()
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        using var otherKey = DevicesTestKey.CreateP256();
        var account = await RegisterAsync(stack, "Player");
        var (sessionId, userToken) = await SignInAsync(stack, "Player");
        var device = (await TryBindAsync(stack, account.Id, sessionId, key, "метка-владельца")).Value;

        // Все сценарии, которые пишут в аудит: успехи и отказы.
        await stack.Services.Binding.BindAsync(account.Id, 0, otherKey.PublicKeySpki, null, CancellationToken.None);
        await stack.Services.Binding.BindAsync(account.Id, sessionId, key.PublicKeySpki, null, CancellationToken.None);
        await stack.Services.Binding.BindAsync(account.Id, sessionId, otherKey.PublicKeySpki, new string('x', 33), CancellationToken.None);
        await stack.Services.Binding.BindAsync(account.Id, sessionId, new byte[10], null, CancellationToken.None);
        await stack.Services.Challenge.CreateAsync(otherKey.PublicKeySpki, CancellationToken.None);

        var burnedChallenge = await ChallengeAsync(stack, key);
        var otherDeviceSignature = otherKey.SignIn(burnedChallenge);
        var afterBurnSignature = key.SignIn(burnedChallenge);
        await stack.Services.SignIn.SignInAsync(424242, new byte[70], CancellationToken.None);
        await stack.Services.SignIn.SignInAsync(burnedChallenge.Id, otherDeviceSignature, CancellationToken.None);
        await stack.Services.SignIn.SignInAsync(burnedChallenge.Id, afterBurnSignature, CancellationToken.None);

        var successChallenge = await ChallengeAsync(stack, key);
        var reusedSignature = key.SignIn(successChallenge);
        var signIn = await SignInByDeviceAsync(stack, successChallenge, key);
        Assert.True(signIn.IsSuccess, $"Вход не прошёл: {signIn.Error}.");
        var success = signIn.Value;
        await stack.Services.SignIn.SignInAsync(successChallenge.Id, reusedSignature, CancellationToken.None);

        var expiredChallenge = await ChallengeAsync(stack, key);
        var lateSignature = key.SignIn(expiredChallenge);
        stack.Clock.UtcNow += TimeSpan.FromMinutes(2);
        await stack.Services.SignIn.SignInAsync(expiredChallenge.Id, lateSignature, CancellationToken.None);

        await stack.Services.Revocation.RevokeAsync(new AccountId(999), device.Id, CancellationToken.None);
        Assert.True((await stack.Services.Revocation.RevokeAsync(account.Id, device.Id, CancellationToken.None)).IsSuccess);
        await stack.Services.Revocation.RevokeAsync(account.Id, device.Id, CancellationToken.None);

        var tokenHash = stack.IdentityStore.Sessions.Single(session => session.Id == success.Session.SessionId).TokenHash;
        var byteSecrets = new[]
        {
            burnedChallenge.Nonce.ToArray(), successChallenge.Nonce.ToArray(), expiredChallenge.Nonce.ToArray(),
            key.PublicKeySpki, otherKey.PublicKeySpki,
            otherDeviceSignature, afterBurnSignature, reusedSignature, lateSignature,
        };
        var textSecrets = new[] { userToken, success.Session.Token, success.Session.Token[2..], tokenHash, "метка-владельца" };

        var events = stack.Audit.Events.ToList();
        foreach (var kind in Enum.GetValues<DeviceAuditKind>())
        {
            Assert.Contains(events, audit => audit.Kind == kind);
        }

        foreach (var audit in events.Select(audit => (object)audit).Concat(stack.Identity.Audit.Events.Select(audit => (object)audit)))
        {
            AssertNoSecrets(audit.ToString() ?? string.Empty, byteSecrets, textSecrets, audit);
            foreach (var property in audit.GetType().GetProperties())
            {
                var value = property.GetValue(audit)?.ToString() ?? string.Empty;
                AssertNoSecrets(value, byteSecrets, textSecrets, audit.GetType().Name + "." + property.Name);
            }
        }
    }

    [Fact]
    public async Task ToString_OfObjectsHoldingSecrets_DoesNotRevealThem()
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        await BindNewDeviceAsync(stack, "Player", key);
        var challengeResult = await stack.Services.Challenge.CreateAsync(key.PublicKeySpki, CancellationToken.None);
        var challenge = challengeResult.Value;
        var nonce = challenge.Nonce.ToArray();
        var signIn = await SignInByDeviceAsync(stack, challenge, key);
        var signature = key.SignIn(challenge);
        Assert.True(signIn.IsSuccess, $"Вход не прошёл: {signIn.Error}.");

        var texts = new[]
        {
            challenge.ToString(), challengeResult.ToString(), $"{challengeResult}",
            signIn.Value.ToString(), signIn.ToString(), $"{signIn}",
            signIn.Value.Device.ToString(), signIn.Value.Device.PublicKey.ToString(),
            DevicesResult<DeviceSignInResult>.Fail(DevicesError.InvalidSignature).ToString(),
        };

        Assert.All(texts, text => AssertNoSecrets(text, new[] { nonce, signature }, new[] { signIn.Value.Session.Token }, "ToString"));
    }

    [Fact]
    public async Task UnknownAndRevokedDevice_AreIndistinguishableToCaller()
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        using var unknownKey = DevicesTestKey.CreateP256();
        var device = await BindNewDeviceAsync(stack, "Player", key);
        var challenge = await ChallengeAsync(stack, key);
        Assert.True((await stack.Services.Revocation.RevokeAsync(device.OwnerId, device.Id, CancellationToken.None)).IsSuccess);

        var unknown = await stack.Services.Challenge.CreateAsync(unknownKey.PublicKeySpki, CancellationToken.None);
        var revoked = await stack.Services.Challenge.CreateAsync(key.PublicKeySpki, CancellationToken.None);
        var revokedSignIn = await stack.Services.SignIn.SignInAsync(challenge.Id, key.SignIn(challenge), CancellationToken.None);

        Assert.Equal(unknown.Error, revoked.Error);
        Assert.Equal(DevicesError.DeviceUnknown, revoked.Error);
        Assert.Equal(unknown.ToString(), revoked.ToString());
        Assert.Equal(DevicesError.DeviceUnknown, revokedSignIn.Error);

        // Аудит различает причины: оператор видит, что устройство отозвано, вызывающий нет.
        var reasons = stack.Audit.Events
            .Where(audit => audit.Kind == DeviceAuditKind.ChallengeRejected)
            .Select(audit => audit.Error)
            .ToList();
        Assert.Contains(DevicesError.DeviceUnknown, reasons);
        Assert.Contains(DevicesError.DeviceRevoked, reasons);
    }

    [Fact]
    public async Task FailedSignIn_CreatesNoSession()
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        using var otherKey = DevicesTestKey.CreateP256();
        await BindNewDeviceAsync(stack, "Player", key);

        await stack.Services.SignIn.SignInAsync(424242, new byte[70], CancellationToken.None);
        var wrongKey = await ChallengeAsync(stack, key);
        await stack.Services.SignIn.SignInAsync(wrongKey.Id, otherKey.SignIn(wrongKey), CancellationToken.None);
        var reused = await ChallengeAsync(stack, key);
        var signature = key.SignIn(reused);
        await stack.Services.SignIn.SignInAsync(reused.Id, signature, CancellationToken.None);
        var second = await stack.Services.SignIn.SignInAsync(reused.Id, signature, CancellationToken.None);

        Assert.Equal(DevicesError.ChallengeUsed, second.Error);
        Assert.Single(stack.IdentityStore.Sessions, session => session.Kind == SessionKind.Device);
        Assert.Single(stack.Audit.Events, audit => audit.Kind == DeviceAuditKind.SignInSucceeded);
    }

    [Fact]
    public async Task RevocationOfForeignDevice_DoesNotRevokeItsSessions()
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        var device = await BindNewDeviceAsync(stack, "Player", key);
        var token = (await SignInByDeviceAsync(stack, await ChallengeAsync(stack, key), key)).Value.Session.Token;
        var alice = await RegisterAsync(stack, "Alice");

        var result = await stack.Services.Revocation.RevokeAsync(alice.Id, device.Id, CancellationToken.None);

        Assert.Equal(DevicesError.DeviceUnknown, result.Error);
        Assert.False(stack.Store.Devices[0].IsRevoked);
        Assert.True((await stack.Identity.Services.TokenValidator.ValidateAsync(token, CancellationToken.None)).IsSuccess);
        Assert.DoesNotContain(stack.Audit.Events, audit => audit.Kind == DeviceAuditKind.DeviceRevoked);
    }

    private static void AssertNoSecrets(string text, byte[][] byteSecrets, string[] textSecrets, object context)
    {
        foreach (var secret in textSecrets.Where(secret => secret.Length > 0))
        {
            Assert.False(text.Contains(secret, StringComparison.Ordinal), $"Секрет найден в {context}: {text.Length} символов.");
        }

        foreach (var secret in byteSecrets)
        {
            Assert.False(text.Contains(Convert.ToBase64String(secret), StringComparison.Ordinal), $"Байты найдены в {context}.");
            Assert.False(text.Contains(Convert.ToHexString(secret), StringComparison.OrdinalIgnoreCase), $"Байты найдены в {context}.");
        }
    }
}
