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
        return FromSigner(signer, signer.Kid);
    }

    /// <summary>Собирает набор из ключа подписи модуля под идентификатором заданного издателя.</summary>
    /// <param name="signer">Ключ подписи модуля.</param>
    /// <param name="kid">Идентификатор ключа издателя: тот же, что в заголовке токенов издателя.</param>
    public static JsonWebKeySet FromSigner(ITokenSigner signer, string kid)
    {
        ArgumentNullException.ThrowIfNull(signer);
        ArgumentException.ThrowIfNullOrEmpty(kid);

        var numbers = signer.ExportPublicNumbers();
        return new JsonWebKeySet(
        [
            new JsonWebKey(
                "RSA",
                JsonWebToken.Algorithm,
                kid,
                "sig",
                Base64Url.EncodeToString(numbers.Modulus.Span),
                Base64Url.EncodeToString(numbers.Exponent.Span)),
        ]);
    }
}
