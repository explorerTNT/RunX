using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RunX.ConsoleServices.Domain;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Издатели токенов: у dauth, aauth, BaaS и Accounts разные идентификаторы ключа при
/// одном ключе RSA. Анонимный токен BaaS подписан этим ключом под идентификатором
/// издателя BaaS, адрес набора ключей в заголовке указывает на BaaS, полезная нагрузка
/// содержит поля настоящего токена.
/// </summary>
public sealed class ConsoleServicesIssuerKeysTests
{
    [Fact]
    public void Issuers_HaveDifferentKidsForSameKey()
    {
        using var context = ConsoleAccountsTestContext.Create();

        var kids = new[] { context.Keys.SigningKid, context.Keys.BaasKid, context.Keys.AccountsKid };
        Assert.Equal(3, kids.Distinct().Count());
        Assert.Equal(context.Signer.Kid, context.Keys.SigningKid);
        Assert.All(kids, kid => Assert.Matches("^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$", kid));

        // Ключ один: модуль и экспонента во всех наборах совпадают.
        var signing = Assert.Single(context.Keys.SigningKeys.Keys);
        foreach (var set in new[] { context.Keys.BaasKeys, context.Keys.AccountsKeys })
        {
            var key = Assert.Single(set.Keys);
            Assert.Equal(signing.N, key.N);
            Assert.Equal(signing.E, key.E);
            Assert.Equal(signing.Alg, key.Alg);
        }

        Assert.Equal(context.Keys.BaasKid, Assert.Single(context.Keys.BaasKeys.Keys).Kid);
        Assert.Equal(context.Keys.AccountsKid, Assert.Single(context.Keys.AccountsKeys.Keys).Kid);
    }

    [Fact]
    public void Issuers_KidsAreStableForSameSigningKey()
    {
        using var first = ConsoleAccountsTestContext.Create();
        using var second = ConsoleAccountsTestContext.Create();

        // Тот же ключ подписи даёт те же идентификаторы издателей: консоль кеширует наборы ключей.
        Assert.Equal(first.Keys.BaasKid, second.Keys.BaasKid);
        Assert.Equal(first.Keys.AccountsKid, second.Keys.AccountsKid);
        Assert.NotEqual(first.Keys.BaasKid, first.Keys.AccountsKid);
    }

    [Fact]
    public void IssueAnonymous_HeaderAndPayloadMatchProtocol()
    {
        using var context = ConsoleAccountsTestContext.Create();

        var issued = context.BaasTokens.IssueAnonymous();
        var token = JsonWebToken.Parse(issued.Token);

        Assert.Equal(BaasTokenService.KeysUrl, token.Header.GetProperty("jku").GetString());
        Assert.Equal(context.Keys.BaasKid, token.Header.GetProperty("kid").GetString());
        Assert.Equal("JWT", token.Header.GetProperty("typ").GetString());
        Assert.Equal("RS256", token.Header.GetProperty("alg").GetString());

        var payload = token.Payload;
        Assert.Equal(
            ["sub", "aud", "bs:sts", "nintendo", "iss", "typ", "bs:grt", "exp", "iat", "jti"],
            payload.EnumerateObject().Select(property => property.Name));
        Assert.Equal(BaasTokenService.ClientId, payload.GetProperty("sub").GetString());
        Assert.Equal(BaasTokenService.ClientId, payload.GetProperty("aud").GetString());
        Assert.Equal([385], payload.GetProperty("bs:sts").EnumerateArray().Select(item => item.GetInt64()));
        Assert.Equal(BaasTokenService.Issuer, payload.GetProperty("iss").GetString());
        Assert.Equal("token", payload.GetProperty("typ").GetString());
        Assert.Equal(1, payload.GetProperty("bs:grt").GetInt32());
        Assert.Equal(context.Clock.UtcNow.ToUnixTimeSeconds(), payload.GetProperty("iat").GetInt64());
        Assert.Equal(context.Clock.UtcNow.AddSeconds(10800).ToUnixTimeSeconds(), payload.GetProperty("exp").GetInt64());
        Assert.True(Guid.TryParseExact(payload.GetProperty("jti").GetString(), "D", out _));

        var nintendo = payload.GetProperty("nintendo");
        Assert.Equal(["dt", "pc", "di", "sn", "ist"], nintendo.EnumerateObject().Select(property => property.Name));
        Assert.Equal(ConsoleIdentity.DeviceType, nintendo.GetProperty("dt").GetString());
        Assert.Equal(ConsoleIdentity.ProductCode, nintendo.GetProperty("pc").GetString());
        Assert.Equal(ConsoleIdentity.Subject, nintendo.GetProperty("di").GetString());
        Assert.Equal(ConsoleIdentity.SerialNumber, nintendo.GetProperty("sn").GetString());
        Assert.False(nintendo.GetProperty("ist").GetBoolean());

        Assert.Equal(10800, issued.ExpiresIn);
    }

    [Fact]
    public void IssueAnonymous_SignatureVerifiesWithBaasKeys()
    {
        using var context = ConsoleAccountsTestContext.Create();

        var token = JsonWebToken.Parse(context.BaasTokens.IssueAnonymous().Token);

        using var rsa = Import(Assert.Single(context.Keys.BaasKeys.Keys));
        Assert.True(rsa.VerifyData(Encoding.ASCII.GetBytes(token.SigningInput), token.Signature.Span, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [Fact]
    public void IssueUserTokens_CarryUserGrantAndDeviceAccount()
    {
        using var context = ConsoleAccountsTestContext.Create();
        const string userId = "0123456789abcdef";
        const string deviceId = "fedcba9876543210";
        var application = new BaasApplicationClaims("0100abcdef012345", "00010000", 1_900_000_000, ConsoleIdentity.EnvironmentId);

        var access = JsonWebToken.Parse(context.BaasTokens.IssueUserToken(userId, deviceId).Token);
        var id = JsonWebToken.Parse(context.BaasTokens.IssueIdToken(userId, deviceId, application).Token);
        var plain = JsonWebToken.Parse(context.BaasTokens.IssueIdToken(userId, deviceId, null).Token);

        Assert.Equal(context.Keys.BaasKid, access.Header.GetProperty("kid").GetString());
        Assert.Equal(BaasTokenService.KeysUrl, access.Header.GetProperty("jku").GetString());
        Assert.Equal(userId, access.Payload.GetProperty("sub").GetString());
        Assert.Equal(2, access.Payload.GetProperty("bs:grt").GetInt32());
        Assert.Equal(deviceId, access.Payload.GetProperty("bs:did").GetString());
        Assert.Equal(7, access.Payload.GetProperty("bs:sts").GetArrayLength());

        Assert.Equal("id_token", id.Payload.GetProperty("typ").GetString());
        Assert.Equal(deviceId, id.Payload.GetProperty("bs:did").GetString());
        Assert.Equal(
            ["ai", "av", "at", "edi"],
            id.Payload.GetProperty("nintendo").EnumerateObject().Select(property => property.Name));
        Assert.False(id.Payload.TryGetProperty("hm", out _));

        // Без токена приложения блока nintendo нет, а не пустой объект.
        Assert.False(plain.Payload.TryGetProperty("nintendo", out _));
    }

    [Fact]
    public void BaasApplicationClaims_ReadAauthTokenWithoutVerification()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var aauth = context.Aauth.IssueApplicationToken("0100abcdef012345", "00010000");

        var claims = BaasApplicationClaims.FromToken(aauth.Token);

        Assert.Equal("0100abcdef012345", claims.ApplicationId);
        Assert.Equal("00010000", claims.ApplicationVersion);
        Assert.Equal(ConsoleIdentity.EnvironmentId, claims.EnvironmentId);
        Assert.Throws<FormatException>(() => BaasApplicationClaims.FromToken("not-a-token"));
    }

    private static RSA Import(JsonWebKey key)
    {
        var rsa = RSA.Create();
        rsa.ImportParameters(new RSAParameters { Modulus = Base64Url.DecodeFromChars(key.N), Exponent = Base64Url.DecodeFromChars(key.E) });
        return rsa;
    }
}
