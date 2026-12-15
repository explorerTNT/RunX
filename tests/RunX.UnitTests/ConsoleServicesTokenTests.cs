using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using RunX.ConsoleServices.Domain;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Полезные нагрузки токенов: у токена устройства поля dauth и блок <c>nintendo</c> с
/// синтетическими значениями, у токена приложения поля aauth и политика <c>FREE</c> без
/// поля <c>ph</c>, у edge-токена форма настоящего значения. Срок токенов: сутки.
/// </summary>
public sealed class ConsoleServicesTokenTests
{
    private const string ClientId = "0123456789abcdef";
    private const string ApplicationId = "0100abcdef012345";
    private const string ApplicationVersion = "00010000";

    [Fact]
    public void IssueDeviceToken_PayloadMatchesProtocol()
    {
        using var signer = TestTokenKey.CreateSigner();
        var clock = new ManualTimeProvider();
        var tokens = new DauthTokenService(new JwtWriter(signer), new SequentialConsoleRandom(), clock);

        var issued = tokens.IssueDeviceToken(ClientId, ist: false);
        var token = Parse(issued.Token);

        var header = token.Header;
        Assert.Equal(DauthTokenService.KeysUrl, header.GetProperty("jku").GetString());
        Assert.Equal(signer.Kid, header.GetProperty("kid").GetString());
        Assert.Equal("JWT", header.GetProperty("typ").GetString());
        Assert.Equal("RS256", header.GetProperty("alg").GetString());

        var payload = token.Payload;
        Assert.Equal(["sub", "iss", "aud", "exp", "iat", "jti", "nintendo"], payload.EnumerateObject().Select(property => property.Name));
        Assert.Equal(ConsoleIdentity.Subject, payload.GetProperty("sub").GetString());
        Assert.Equal(DauthTokenService.Issuer, payload.GetProperty("iss").GetString());
        Assert.Equal(ClientId, payload.GetProperty("aud").GetString());
        Assert.Equal(clock.UtcNow.ToUnixTimeSeconds(), payload.GetProperty("iat").GetInt64());
        Assert.Equal(clock.UtcNow.AddSeconds(86400).ToUnixTimeSeconds(), payload.GetProperty("exp").GetInt64());
        Assert.True(Guid.TryParseExact(payload.GetProperty("jti").GetString(), "D", out _));

        var nintendo = payload.GetProperty("nintendo");
        Assert.Equal(["sn", "pc", "dt", "ist"], nintendo.EnumerateObject().Select(property => property.Name));
        Assert.Equal(ConsoleIdentity.SerialNumber, nintendo.GetProperty("sn").GetString());
        Assert.Equal("HAC", nintendo.GetProperty("pc").GetString());
        Assert.Equal("NX Prod 1", nintendo.GetProperty("dt").GetString());
        Assert.False(nintendo.GetProperty("ist").GetBoolean());

        Assert.Equal(86400, issued.ExpiresIn);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IssueDeviceToken_IstIsEchoedFromRequest(bool ist)
    {
        using var signer = TestTokenKey.CreateSigner();
        var tokens = new DauthTokenService(new JwtWriter(signer), new SequentialConsoleRandom(), new ManualTimeProvider());

        var token = Parse(tokens.IssueDeviceToken(ClientId, ist).Token);

        Assert.Equal(ist, token.Payload.GetProperty("nintendo").GetProperty("ist").GetBoolean());
    }

    [Fact]
    public void IssueDeviceToken_TokensHaveDifferentIdentifiers()
    {
        using var signer = TestTokenKey.CreateSigner();
        var tokens = new DauthTokenService(new JwtWriter(signer), new SequentialConsoleRandom(), new ManualTimeProvider());

        var first = Parse(tokens.IssueDeviceToken(ClientId, false).Token);
        var second = Parse(tokens.IssueDeviceToken(ClientId, false).Token);

        Assert.NotEqual(first.Payload.GetProperty("jti").GetString(), second.Payload.GetProperty("jti").GetString());
        Assert.NotEqual(first.Compact, second.Compact);
    }

    [Fact]
    public void IssueDeviceToken_RejectsEmptyClient()
    {
        using var signer = TestTokenKey.CreateSigner();
        var tokens = new DauthTokenService(new JwtWriter(signer), new SequentialConsoleRandom(), new ManualTimeProvider());

        Assert.Throws<ArgumentException>(() => tokens.IssueDeviceToken("", false));
        Assert.Throws<ArgumentNullException>(() => tokens.IssueDeviceToken(null!, false));
    }

    [Fact]
    public void IssueApplicationToken_PayloadMatchesProtocol()
    {
        using var signer = TestTokenKey.CreateSigner();
        var clock = new ManualTimeProvider();
        var tokens = new AauthTokenService(new JwtWriter(signer), new SequentialConsoleRandom(), clock);

        var issued = tokens.IssueApplicationToken(ApplicationId, ApplicationVersion);
        var token = Parse(issued.Token);

        var header = token.Header;
        Assert.Equal(AauthTokenService.KeysUrl, header.GetProperty("jku").GetString());
        Assert.Equal(signer.Kid, header.GetProperty("kid").GetString());
        Assert.Equal("JWT", header.GetProperty("typ").GetString());
        Assert.Equal("RS256", header.GetProperty("alg").GetString());

        var payload = token.Payload;
        Assert.Equal(["sub", "exp", "iat", "iss", "jti", "nintendo"], payload.EnumerateObject().Select(property => property.Name));
        Assert.Equal(ApplicationId, payload.GetProperty("sub").GetString());
        Assert.Equal(clock.UtcNow.ToUnixTimeSeconds(), payload.GetProperty("iat").GetInt64());
        Assert.Equal(clock.UtcNow.AddSeconds(86400).ToUnixTimeSeconds(), payload.GetProperty("exp").GetInt64());
        Assert.Equal(AauthTokenService.Issuer, payload.GetProperty("iss").GetString());
        Assert.True(Guid.TryParseExact(payload.GetProperty("jti").GetString(), "D", out _));

        var nintendo = payload.GetProperty("nintendo");
        Assert.Equal(["ai", "av", "at", "edi", "opp"], nintendo.EnumerateObject().Select(property => property.Name));
        Assert.Equal(ApplicationId, nintendo.GetProperty("ai").GetString());
        Assert.Equal(ApplicationVersion, nintendo.GetProperty("av").GetString());
        Assert.Equal(clock.UtcNow.ToUnixTimeSeconds(), nintendo.GetProperty("at").GetInt64());
        Assert.Equal(ConsoleIdentity.EnvironmentId, nintendo.GetProperty("edi").GetString());
        Assert.Equal("FREE", nintendo.GetProperty("opp").GetString());

        // Подписка не требуется, поэтому поля ph в токене нет.
        Assert.False(payload.TryGetProperty("ph", out _));
        Assert.False(nintendo.TryGetProperty("ph", out _));
        Assert.Equal(86400, issued.ExpiresIn);
    }

    [Fact]
    public void IssueApplicationToken_RejectsEmptyArguments()
    {
        using var signer = TestTokenKey.CreateSigner();
        var tokens = new AauthTokenService(new JwtWriter(signer), new SequentialConsoleRandom(), new ManualTimeProvider());

        Assert.Throws<ArgumentException>(() => tokens.IssueApplicationToken("", ApplicationVersion));
        Assert.Throws<ArgumentNullException>(() => tokens.IssueApplicationToken(ApplicationId, null!));
    }

    [Fact]
    public void IssueEdgeToken_HasDocumentedShape()
    {
        using var signer = TestTokenKey.CreateSigner();
        var clock = new ManualTimeProvider();
        var tokens = new DauthTokenService(new JwtWriter(signer), new SequentialConsoleRandom(), clock);
        var expiresAt = clock.UtcNow.AddSeconds(86400).ToUnixTimeSeconds();

        var issued = tokens.IssueEdgeToken();

        Assert.Equal(86400, issued.ExpiresIn);
        var parts = issued.Token.Split('~');
        Assert.Equal(4, parts.Length);
        Assert.Equal($"exp={expiresAt}", parts[0]);
        Assert.Equal("acl=/*", parts[1]);
        var data = parts[2].Split('.');
        Assert.Equal($"data=sub={ConsoleIdentity.Subject}", data[0]);
        Assert.Equal($"sn={ConsoleIdentity.SerialNumber}", data[1]);
        Assert.True(Guid.TryParseExact(data[2]["id=".Length..], "D", out _));
        Assert.Matches("^hmac=[0-9a-f]{64}$", parts[3]);
        Assert.NotEqual(issued.Token, tokens.IssueEdgeToken().Token);
    }

    [Fact]
    public void IssuedToken_RejectsEmptyValuesAndHidesToken()
    {
        Assert.Throws<ArgumentException>(() => new IssuedToken("", 86400));
        Assert.Throws<ArgumentOutOfRangeException>(() => new IssuedToken("token", 0));

        var issued = new IssuedToken("secret-value", 86400);

        Assert.DoesNotContain("secret-value", issued.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void JsonWebToken_TextFormHidesToken()
    {
        using var signer = TestTokenKey.CreateSigner();
        var compact = new JwtWriter(signer).Write(DauthTokenService.KeysUrl, new Dictionary<string, object> { ["sub"] = "abc" }).Compact;

        var token = Parse(compact);

        Assert.DoesNotContain(compact, token.ToString(), StringComparison.Ordinal);
        Assert.Equal(compact, token.Compact);
    }

    [Fact]
    public void Constructor_RejectsMissingDependencies()
    {
        using var signer = TestTokenKey.CreateSigner();
        var writer = new JwtWriter(signer);
        var random = new SequentialConsoleRandom();
        var clock = new ManualTimeProvider();

        Assert.Throws<ArgumentNullException>(() => new DauthTokenService(null!, random, clock));
        Assert.Throws<ArgumentNullException>(() => new DauthTokenService(writer, null!, clock));
        Assert.Throws<ArgumentNullException>(() => new AauthTokenService(writer, random, null!));
    }

    [Fact]
    public void Token_SignatureVerifiesWithSignerPublicKey()
    {
        using var signer = TestTokenKey.CreateSigner();
        var tokens = new AauthTokenService(new JwtWriter(signer), new SequentialConsoleRandom(), new ManualTimeProvider());
        var issued = tokens.IssueApplicationToken(ApplicationId, ApplicationVersion);
        var token = Parse(issued.Token);
        var numbers = signer.ExportPublicNumbers();
        using var rsa = RSA.Create();
        rsa.ImportParameters(new RSAParameters { Modulus = numbers.Modulus.ToArray(), Exponent = numbers.Exponent.ToArray() });

        Assert.True(rsa.VerifyData(Encoding.ASCII.GetBytes(token.SigningInput), token.Signature.Span, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    // Подпись для разбора: третья часть компактной записи.
    private static JsonWebToken Parse(string compact)
    {
        var parts = compact.Split('.');
        return new JsonWebToken(compact, Base64Url.DecodeFromChars(parts[2]));
    }
}
