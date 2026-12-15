using System.Buffers.Text;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Набор ключей (JWKS), по которому консоль проверяет подпись токенов: один ключ RSA
/// с алгоритмом RS256 и стабильным идентификатором.
/// </summary>
/// <param name="Keys">Ключи набора.</param>
public sealed record JsonWebKeySet(IReadOnlyList<JsonWebKey> Keys)
{
    /// <summary>Собирает набор из одного ключа подписи модуля.</summary>
    public static JsonWebKeySet FromSigner(ITokenSigner signer)
    {
        ArgumentNullException.ThrowIfNull(signer);

        var numbers = signer.ExportPublicNumbers();
        return new JsonWebKeySet(
        [
            new JsonWebKey(
                "RSA",
                JsonWebToken.Algorithm,
                signer.Kid,
                "sig",
                Base64Url.EncodeToString(numbers.Modulus.Span),
                Base64Url.EncodeToString(numbers.Exponent.Span)),
        ]);
    }
}
