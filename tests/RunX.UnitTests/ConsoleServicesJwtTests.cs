using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServices.Domain;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Сборка JWT: три части в base64url без дополнения, заголовок и полезная нагрузка
/// разбираются, подпись RS256 проверяется открытым ключом из набора ключей по
/// идентификатору ключа и не проверяется после изменения полезной нагрузки.
/// </summary>
public sealed class ConsoleServicesJwtTests
{
    private const string KeysUrl = "https://dcert-lp1.ndas.srv.nintendo.net/keys";

    [Fact]
    public void Write_ReturnsThreeBase64UrlParts()
    {
        using var signer = TestTokenKey.CreateSigner();
        var token = new JwtWriter(signer).Write(KeysUrl, Payload("abc"));

        var parts = token.Compact.Split('.');
        Assert.Equal(3, parts.Length);
        Assert.All(parts, part => Assert.Matches("^[A-Za-z0-9_-]+$", part));
        Assert.Equal(token.SigningInput, parts[0] + "." + parts[1]);
        Assert.Equal(token.Signature.ToArray(), Base64Url.DecodeFromChars(parts[2]));

        // RSA 2048: подпись 256 байт.
        Assert.Equal(256, token.Signature.Length);
    }

    [Fact]
    public void Write_HeaderAndPayloadParseAsJson()
    {
        using var signer = TestTokenKey.CreateSigner();
        var token = new JwtWriter(signer).Write(KeysUrl, Payload("abc"));

        var header = token.Header;
        Assert.Equal(KeysUrl, header.GetProperty("jku").GetString());
        Assert.Equal(signer.Kid, header.GetProperty("kid").GetString());
        Assert.Equal("JWT", header.GetProperty("typ").GetString());
        Assert.Equal("RS256", header.GetProperty("alg").GetString());
        Assert.Equal(["jku", "kid", "typ", "alg"], header.EnumerateObject().Select(property => property.Name));

        var payload = token.Payload;
        Assert.Equal("abc", payload.GetProperty("sub").GetString());
        Assert.False(payload.GetProperty("nintendo").GetProperty("ist").GetBoolean());
    }

    [Fact]
    public void Write_KidMatchesSigner()
    {
        using var signer = TestTokenKey.CreateSigner();

        var token = new JwtWriter(signer).Write(KeysUrl, Payload("abc"));

        Assert.Equal(signer.Kid, new JwtWriter(signer).Kid);
        Assert.Equal(signer.Kid, token.Header.GetProperty("kid").GetString());
    }

    [Fact]
    public void Write_SignatureVerifiesWithKeyFromJwksByKid()
    {
        using var signer = TestTokenKey.CreateSigner();
        var token = new JwtWriter(signer).Write(KeysUrl, Payload("abc"));
        var key = Assert.Single(JsonWebKeySet.FromSigner(signer).Keys, candidate => candidate.Kid == token.Header.GetProperty("kid").GetString());

        using var rsa = ImportKey(key);
        Assert.True(rsa.VerifyData(Encoding.ASCII.GetBytes(token.SigningInput), token.Signature.Span, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [Fact]
    public void Write_TamperedPayloadDoesNotVerify()
    {
        using var signer = TestTokenKey.CreateSigner();
        var token = new JwtWriter(signer).Write(KeysUrl, Payload("abc"));
        var headerPart = token.SigningInput.Split('.')[0];
        var forgedInput = headerPart + "." + Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(Payload("evil"), ConsoleJson.Options));
        using var rsa = ImportKey(Assert.Single(JsonWebKeySet.FromSigner(signer).Keys));

        Assert.False(rsa.VerifyData(Encoding.ASCII.GetBytes(forgedInput), token.Signature.Span, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [Fact]
    public void Write_OtherKeyDoesNotVerify()
    {
        using var signer = TestTokenKey.CreateSigner();
        var token = new JwtWriter(signer).Write("https://acert-lp1.ndas.srv.nintendo.net/keys", Payload("abc"));
        using var unrelated = RSA.Create(2048);

        // Адрес набора ключей берётся из аргумента: у токенов приложения он свой.
        Assert.Equal("https://acert-lp1.ndas.srv.nintendo.net/keys", token.Header.GetProperty("jku").GetString());
        Assert.False(unrelated.VerifyData(Encoding.ASCII.GetBytes(token.SigningInput), token.Signature.Span, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("a.b")]
    [InlineData("a.b.c.d")]
    [InlineData(".b.c")]
    [InlineData("a..c")]
    [InlineData("a.b.")]
    public void Constructor_RejectsTokensWithoutThreeParts(string compact) =>
        Assert.Throws<ArgumentException>(() => new JsonWebToken(compact, []));

    [Fact]
    public void Write_RejectsMissingArguments()
    {
        using var signer = TestTokenKey.CreateSigner();
        var writer = new JwtWriter(signer);

        Assert.Throws<ArgumentNullException>(() => new JwtWriter(null!));
        Assert.Throws<ArgumentException>(() => writer.Write("", Payload("abc")));
        Assert.ThrowsAny<ArgumentException>(() => writer.Write(null!, Payload("abc")));
    }

    private static Dictionary<string, object> Payload(string subject) =>
        new()
        {
            ["sub"] = subject,
            ["nintendo"] = new Dictionary<string, object> { ["ist"] = false },
        };

    private static RSA ImportKey(JsonWebKey key)
    {
        var rsa = RSA.Create();
        rsa.ImportParameters(new RSAParameters { Modulus = Base64Url.DecodeFromChars(key.N), Exponent = Base64Url.DecodeFromChars(key.E) });
        return rsa;
    }
}
