using System.Formats.Asn1;
using System.Security.Cryptography;
using RunX.Devices.Adapters;
using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.Identity.Domain;
using RunX.SecurityTests.Support.Devices;
using static RunX.SecurityTests.DevicesSecurityTestSupport;

namespace RunX.SecurityTests;

/// <summary>
/// Защита входа по ключу: вызов нельзя использовать повторно (в том числе параллельно),
/// подпись по другому сообщению, другим ключом или не в DER не проходит, ключи других
/// кривых и других записей отклоняются, срок вызова соблюдается.
/// </summary>
public class DevicesChallengeSecurityTests
{
    private const int ParallelAttempts = 8;

    [Fact]
    public async Task Challenge_CannotBeUsedTwice_EvenInParallel()
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        var device = await BindNewDeviceAsync(stack, "Player", key);
        var challenge = await ChallengeAsync(stack, key);
        var signatures = Enumerable.Range(0, ParallelAttempts).Select(_ => key.SignIn(challenge)).ToArray();

        var results = await Task.WhenAll(signatures.Select(signature =>
            Task.Run(() => stack.Services.SignIn.SignInAsync(challenge.Id, signature, CancellationToken.None))));

        // Ровно одна попытка проходит: погашение вызова атомарно, остальные получают ChallengeUsed и не создают сессий.
        Assert.Single(results, result => result.IsSuccess);
        Assert.All(results.Where(result => result.IsError), result => Assert.Equal(DevicesError.ChallengeUsed, result.Error));
        var sessions = stack.IdentityStore.Sessions.Where(session => session.Kind == SessionKind.Device).ToList();
        Assert.Single(sessions);
        Assert.False(sessions[0].IsRevoked);
        Assert.Single(await stack.Store.ListAsync(device.Id, CancellationToken.None));
        Assert.Single(stack.Audit.Events, audit => audit.Kind == DeviceAuditKind.SignInSucceeded);
        Assert.Equal(
            ParallelAttempts - 1,
            stack.Audit.Events.Count(audit => audit.Kind == DeviceAuditKind.SignInRejected && audit.Error == DevicesError.ChallengeUsed));
    }

    [Theory]
    [InlineData("other-nonce")]
    [InlineData("other-prefix")]
    [InlineData("nonce-only")]
    [InlineData("prefix-only")]
    [InlineData("nonce-without-last-byte")]
    public async Task SignIn_SignatureOverOtherMessage_IsRejected(string variant)
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        await BindNewDeviceAsync(stack, "Player", key);
        var challenge = await ChallengeAsync(stack, key);
        var nonce = challenge.Nonce.ToArray();
        var prefix = "RunX-Device-SignIn-v1"u8.ToArray();
        byte[] message = variant switch
        {
            "other-nonce" => [.. prefix, .. new byte[32]],
            "other-prefix" => [.. "RunX-Device-SignIn-v2"u8.ToArray(), .. nonce],
            "nonce-only" => nonce,
            "prefix-only" => prefix,
            _ => [.. prefix, .. nonce[..^1]],
        };

        var result = await stack.Services.SignIn.SignInAsync(challenge.Id, key.Sign(message), CancellationToken.None);

        Assert.Equal(DevicesError.InvalidSignature, result.Error);
        Assert.DoesNotContain(stack.IdentityStore.Sessions, session => session.Kind == SessionKind.Device);
    }

    [Fact]
    public async Task SignIn_SignatureByOtherDevice_IsRejected()
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        using var otherKey = DevicesTestKey.CreateP256();
        await BindNewDeviceAsync(stack, "Player", key);
        await BindNewDeviceAsync(stack, "Other", otherKey);
        var challenge = await ChallengeAsync(stack, key);

        var result = await SignInByDeviceAsync(stack, challenge, otherKey);

        // Ключ второго устройства не открывает первое, даже если оба принадлежат системе.
        Assert.Equal(DevicesError.InvalidSignature, result.Error);
        Assert.DoesNotContain(stack.IdentityStore.Sessions, session => session.Kind == SessionKind.Device);
    }

    [Fact]
    public async Task SignIn_SignatureInIeeeFormat_IsRejected()
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        await BindNewDeviceAsync(stack, "Player", key);
        var challenge = await ChallengeAsync(stack, key);

        var result = await stack.Services.SignIn.SignInAsync(
            challenge.Id, key.Sign(DeviceSignInMessage.Build(challenge.Nonce), DSASignatureFormat.IeeeP1363FixedFieldConcatenation), CancellationToken.None);

        // Подпись верна математически, но запись не DER: принимается только DER.
        Assert.Equal(DevicesError.InvalidSignature, result.Error);
    }

    [Fact]
    public async Task SignIn_TamperedSignature_IsRejected()
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        await BindNewDeviceAsync(stack, "Player", key);
        var challenge = await ChallengeAsync(stack, key);
        var signature = key.SignIn(challenge);
        signature[^1] ^= 0x01;

        var result = await stack.Services.SignIn.SignInAsync(challenge.Id, signature, CancellationToken.None);

        Assert.Equal(DevicesError.InvalidSignature, result.Error);
    }

    [Theory]
    [InlineData("nistP384")]
    [InlineData("nistP521")]
    public async Task Bind_KeyOfOtherCurve_IsRejected(string curveName)
    {
        var stack = Create();
        using var key = DevicesTestKey.Create(ECCurve.CreateFromFriendlyName(curveName));
        var account = await RegisterAsync(stack, "Player");
        var (sessionId, _) = await SignInAsync(stack, "Player");

        var result = await TryBindAsync(stack, account.Id, sessionId, key);

        Assert.Equal(DevicesError.InvalidPublicKey, result.Error);
        Assert.Empty(stack.Store.Devices);
        Assert.Equal(DeviceKeyCheck.Unsupported, new EcdsaDeviceKeyVerifier().Check(key.PublicKeySpki));
    }

    [Fact]
    public async Task Bind_KeyInNonCanonicalEncoding_IsRejected()
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        using var rsa = RSA.Create(2048);
        var account = await RegisterAsync(stack, "Player");
        var (sessionId, _) = await SignInAsync(stack, "Player");
        var verifier = new EcdsaDeviceKeyVerifier();

        // Тот же ключ P-256 со сжатой точкой, с лишним байтом в конце и ключ RSA: ни одна запись не принимается.
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(key.PublicKeySpki, out _);
        var compressed = BuildCompressedSpki(ecdsa.ExportParameters(false));
        byte[] trailing = [.. key.PublicKeySpki, 0];
        Assert.Equal(DeviceKeyCheck.Unsupported, verifier.Check(compressed));
        Assert.Equal(DeviceKeyCheck.Unsupported, verifier.Check(trailing));
        Assert.Equal(DeviceKeyCheck.Unsupported, verifier.Check(rsa.ExportSubjectPublicKeyInfo()));

        Assert.Equal(DevicesError.InvalidPublicKey, (await stack.Services.Binding.BindAsync(account.Id, sessionId, compressed, null, CancellationToken.None)).Error);
        Assert.Equal(DevicesError.InvalidPublicKey, (await stack.Services.Binding.BindAsync(account.Id, sessionId, trailing, null, CancellationToken.None)).Error);
        Assert.Equal(DevicesError.InvalidPublicKey, (await stack.Services.Binding.BindAsync(account.Id, sessionId, rsa.ExportSubjectPublicKeyInfo(), null, CancellationToken.None)).Error);
        Assert.Empty(stack.Store.Devices);
    }

    [Fact]
    public async Task Bind_SameKeyWithDifferentEncoding_CannotCreateSecondDevice()
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        var device = await BindNewDeviceAsync(stack, "Player", key);
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(key.PublicKeySpki, out _);
        var compressed = BuildCompressedSpki(ecdsa.ExportParameters(false));
        var (sessionId, _) = await SignInAsync(stack, "Player");

        var result = await stack.Services.Binding.BindAsync(device.OwnerId, sessionId, compressed, null, CancellationToken.None);

        // Если бы запись сжатой точкой принималась, один ключ завёл бы два устройства и обошёл уникальность.
        Assert.Equal(DevicesError.InvalidPublicKey, result.Error);
        Assert.Single(stack.Store.Devices);
    }

    [Fact]
    public async Task ExpiredChallenge_CannotBeUsed()
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        await BindNewDeviceAsync(stack, "Player", key);
        var challenge = await ChallengeAsync(stack, key);
        var signature = key.SignIn(challenge);
        stack.Clock.UtcNow += TimeSpan.FromMinutes(2);

        var result = await stack.Services.SignIn.SignInAsync(challenge.Id, signature, CancellationToken.None);

        Assert.Equal(DevicesError.ChallengeExpired, result.Error);
        Assert.DoesNotContain(stack.IdentityStore.Sessions, session => session.Kind == SessionKind.Device);
    }

    [Fact]
    public async Task RevokedDevice_CannotSignInWithChallengeIssuedBeforeRevocation()
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        var device = await BindNewDeviceAsync(stack, "Player", key);
        var challenge = await ChallengeAsync(stack, key);
        var signature = key.SignIn(challenge);

        Assert.True((await stack.Services.Revocation.RevokeAsync(device.OwnerId, device.Id, CancellationToken.None)).IsSuccess);
        var result = await stack.Services.SignIn.SignInAsync(challenge.Id, signature, CancellationToken.None);

        Assert.Equal(DevicesError.DeviceUnknown, result.Error);
        Assert.DoesNotContain(stack.IdentityStore.Sessions, session => session.Kind == SessionKind.Device);
    }

    [Fact]
    public async Task Challenge_ToString_DoesNotRevealNonce()
    {
        var stack = Create();
        using var key = DevicesTestKey.CreateP256();
        await BindNewDeviceAsync(stack, "Player", key);
        var result = await stack.Services.Challenge.CreateAsync(key.PublicKeySpki, CancellationToken.None);

        var nonce = result.Value.Nonce.ToArray();
        var texts = new[] { result.Value.ToString(), result.ToString(), $"{result.Value}", $"{result}" };

        Assert.All(texts, text => AssertNoBytes(text, nonce));
    }

    // SubjectPublicKeyInfo с именованной кривой P-256 и сжатой точкой EC.
    private static byte[] BuildCompressedSpki(ECParameters parameters)
    {
        var point = new byte[33];
        point[0] = (byte)((parameters.Q.Y![^1] & 1) == 0 ? 0x02 : 0x03);
        parameters.Q.X!.CopyTo(point, 1);

        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier("1.2.840.10045.2.1");
                writer.WriteObjectIdentifier(EcdsaDeviceKeyVerifier.P256CurveOid);
            }

            writer.WriteBitString(point);
        }

        return writer.Encode();
    }

    private static void AssertNoBytes(string text, byte[] bytes)
    {
        Assert.DoesNotContain(Convert.ToHexString(bytes), text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Convert.ToBase64String(bytes), text, StringComparison.Ordinal);
    }
}
