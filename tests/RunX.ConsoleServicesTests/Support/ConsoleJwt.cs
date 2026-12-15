using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RunX.ConsoleServicesTests.Support;

/// <summary>
/// Разбор и проверка JWT, выданных службами консоли: заголовок, полезная нагрузка
/// и подпись RS256 по ключу из набора ключей.
/// </summary>
internal static class ConsoleJwt
{
    /// <summary>Заголовок токена.</summary>
    public static JsonElement Header(string token) => Parse(token).Header;

    /// <summary>Полезная нагрузка токена.</summary>
    public static JsonElement Payload(string token) => Parse(token).Payload;

    /// <summary>Проверяет, что у токена три части в base64url и подпись сходится с ключом набора с тем же <c>kid</c>.</summary>
    public static void VerifySignature(string token, JsonElement jwks)
    {
        var parts = token.Split('.');
        Assert.Equal(3, parts.Length);
        Assert.All(parts, part => Assert.Matches("^[A-Za-z0-9_-]+$", part));

        var header = Header(token);
        var kid = header.GetProperty("kid").GetString();
        var key = Assert.Single(jwks.GetProperty("keys").EnumerateArray(), candidate => candidate.GetProperty("kid").GetString() == kid);

        using var rsa = RSA.Create();
        rsa.ImportParameters(new RSAParameters
        {
            Modulus = Base64Url.DecodeFromChars(key.GetProperty("n").GetString()!),
            Exponent = Base64Url.DecodeFromChars(key.GetProperty("e").GetString()!),
        });
        var signature = Base64Url.DecodeFromChars(parts[2]);
        Assert.Equal(256, signature.Length);
        Assert.True(
            rsa.VerifyData(Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]), signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1),
            "Подпись токена не сошлась с ключом из набора ключей.");
    }

    private static (JsonElement Header, JsonElement Payload) Parse(string token)
    {
        var parts = token.Split('.');
        Assert.Equal(3, parts.Length);
        return (Read(parts[0]), Read(parts[1]));
    }

    private static JsonElement Read(string encoded)
    {
        using var document = JsonDocument.Parse(Base64Url.DecodeFromChars(encoded));
        return document.RootElement.Clone();
    }
}
