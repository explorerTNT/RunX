using System.Security.Cryptography;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Подпись токенов стандартной библиотекой (<see cref="RSA"/>): RSASSA-PKCS1-v1_5 с SHA-256,
/// то есть алгоритм RS256. Самодельной криптографии нет. Идентификатор ключа выводится из
/// открытого ключа, поэтому он стабилен, пока ключ не сменился.
/// </summary>
public sealed class RsaTokenSigner : ITokenSigner, IDisposable
{
    private readonly RSA _rsa;

    /// <summary>Создаёт ключ подписи и забирает владение объектом <paramref name="rsa"/>: освобождение ключа освобождает и его.</summary>
    public RsaTokenSigner(RSA rsa)
    {
        ArgumentNullException.ThrowIfNull(rsa);

        try
        {
            Kid = TokenIdentifier.Format(SHA256.HashData(rsa.ExportSubjectPublicKeyInfo()));
            _rsa = rsa;
        }
        catch
        {
            rsa.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public string Kid { get; }

    /// <inheritdoc />
    public byte[] Sign(ReadOnlySpan<byte> data) => _rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

    /// <inheritdoc />
    public bool Verify(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature) =>
        signature.Length == _rsa.KeySize / 8
        && _rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

    /// <inheritdoc />
    public RsaPublicNumbers ExportPublicNumbers()
    {
        var parameters = _rsa.ExportParameters(includePrivateParameters: false);
        return new RsaPublicNumbers(WithoutLeadingZeros(parameters.Modulus ?? []), parameters.Exponent ?? []);
    }

    /// <inheritdoc />
    public void Dispose() => _rsa.Dispose();

    // Запись JWA: старшие нулевые байты модуля не кодируются.
    private static byte[] WithoutLeadingZeros(byte[] bytes)
    {
        var offset = 0;
        while (offset < bytes.Length - 1 && bytes[offset] == 0)
        {
            offset++;
        }

        return bytes[offset..];
    }
}
