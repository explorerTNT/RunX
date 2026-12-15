using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Создаёт подписанные токены: собирает заголовок и полезную нагрузку в JSON, кодирует их
/// в base64url и подписывает через порт криптографии. Никаких пакетов для JWT: компактная
/// запись собирается вручную.
/// </summary>
public sealed class JwtWriter
{
    private readonly ITokenSigner _signer;

    /// <summary>Создаёт сборщик токенов над ключом подписи.</summary>
    public JwtWriter(ITokenSigner signer)
    {
        ArgumentNullException.ThrowIfNull(signer);
        _signer = signer;
    }

    /// <summary>Идентификатор ключа подписи: попадает в заголовок токена и в набор ключей.</summary>
    public string Kid => _signer.Kid;

    /// <summary>Подписывает полезную нагрузку ключом модуля.</summary>
    /// <param name="keysUrl">Адрес набора ключей (<c>jku</c>), по которому проверяется подпись.</param>
    /// <param name="payload">Полезная нагрузка токена.</param>
    public JsonWebToken Write<TPayload>(string keysUrl, TPayload payload)
    {
        ArgumentException.ThrowIfNullOrEmpty(keysUrl);
        ArgumentNullException.ThrowIfNull(payload);

        var header = new JwtHeader(keysUrl, _signer.Kid, JsonWebToken.HeaderType, JsonWebToken.Algorithm);
        var signingInput = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(header, ConsoleJson.Options))
            + "." + Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(payload, ConsoleJson.Options));
        var signature = _signer.Sign(Encoding.ASCII.GetBytes(signingInput));
        return new JsonWebToken(signingInput + "." + Base64Url.EncodeToString(signature), signature);
    }
}
