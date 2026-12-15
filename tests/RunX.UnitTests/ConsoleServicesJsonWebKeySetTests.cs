using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RunX.ConsoleServices.Domain;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Набор ключей: содержит модуль и экспоненту в base64url, имена полей как в протоколе,
/// идентификатор ключа совпадает с <c>kid</c> токена, и по модулю с экспонентой подпись
/// токена проверяется.
/// </summary>
public sealed class ConsoleServicesJsonWebKeySetTests
{
    private const string KeysUrl = "https://dcert-lp1.ndas.srv.nintendo.net/keys";

    [Fact]
    public void FromSigner_ExposesModulusAndExponent()
    {
        using var signer = TestTokenKey.CreateSigner();

        var key = Assert.Single(JsonWebKeySet.FromSigner(signer).Keys);

        Assert.Equal("RSA", key.Kty);
        Assert.Equal("RS256", key.Alg);
        Assert.Equal("sig", key.Use);
        Assert.Equal(signer.Kid, key.Kid);
        Assert.Equal("AQAB", key.E);
        Assert.Equal([1, 0, 1], Base64Url.DecodeFromChars(key.E));

        // Модуль 2048-битного ключа: 256 байт, без ведущего нуля.
        var modulus = Base64Url.DecodeFromChars(key.N);
        Assert.Equal(256, modulus.Length);
        Assert.NotEqual(0, modulus[0]);
    }

    [Fact]
    public void FromSigner_TokenSignatureVerifiesByModulusAndExponent()
    {
        using var signer = TestTokenKey.CreateSigner();
        var token = new JwtWriter(signer).Write(KeysUrl, new Dictionary<string, object> { ["sub"] = "abc" });
        var key = Assert.Single(JsonWebKeySet.FromSigner(signer).Keys);

        using var rsa = RSA.Create();
        rsa.ImportParameters(new RSAParameters { Modulus = Base64Url.DecodeFromChars(key.N), Exponent = Base64Url.DecodeFromChars(key.E) });
        Assert.True(rsa.VerifyData(Encoding.ASCII.GetBytes(token.SigningInput), token.Signature.Span, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [Fact]
    public void Serialize_UsesProtocolFieldNames()
    {
        using var signer = TestTokenKey.CreateSigner();

        var json = JsonSerializer.Serialize(JsonWebKeySet.FromSigner(signer), ConsoleJson.Options);

        using var document = JsonDocument.Parse(json);
        var key = Assert.Single(document.RootElement.GetProperty("keys").EnumerateArray());
        Assert.Equal(["kty", "alg", "kid", "use", "n", "e"], key.EnumerateObject().Select(property => property.Name));
        Assert.Equal(signer.Kid, key.GetProperty("kid").GetString());
        Assert.Equal("AQAB", key.GetProperty("e").GetString());
        Assert.Equal(342, key.GetProperty("n").GetString()!.Length);
    }

    [Fact]
    public void FromSigner_KidIsUuidShaped()
    {
        using var signer = TestTokenKey.CreateSigner();

        var key = Assert.Single(JsonWebKeySet.FromSigner(signer).Keys);

        Assert.Matches("^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$", key.Kid);
    }

    [Fact]
    public void FromSigner_RejectsNullSigner()
    {
        Assert.Throws<ArgumentNullException>(() => JsonWebKeySet.FromSigner(null!));
    }
}
