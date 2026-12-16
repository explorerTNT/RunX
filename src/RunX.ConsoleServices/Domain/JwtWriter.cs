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
/// <remarks>
/// Ключ подписи у модуля один, но издателей несколько (dauth и aauth, BaaS, Accounts).
/// Консоль кеширует наборы ключей и связывает идентификатор ключа с издателем, поэтому
/// каждый издатель получает собственный идентификатор в заголовке токена.
/// </remarks>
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

    /// <summary>Подписывает полезную нагрузку ключом модуля с идентификатором самого ключа.</summary>
    /// <param name="keysUrl">Адрес набора ключей (<c>jku</c>), по которому проверяется подпись.</param>
    /// <param name="payload">Полезная нагрузка токена.</param>
    public JsonWebToken Write<TPayload>(string keysUrl, TPayload payload) => Write(keysUrl, _signer.Kid, payload);

    /// <summary>Подписывает полезную нагрузку ключом модуля с идентификатором ключа заданного издателя.</summary>
    /// <param name="keysUrl">Адрес набора ключей (<c>jku</c>), по которому проверяется подпись.</param>
    /// <param name="kid">Идентификатор ключа издателя: тот же, что в наборе ключей издателя.</param>
    /// <param name="payload">Полезная нагрузка токена.</param>
    public JsonWebToken Write<TPayload>(string keysUrl, string kid, TPayload payload)
    {
        ArgumentException.ThrowIfNullOrEmpty(keysUrl);
        ArgumentException.ThrowIfNullOrEmpty(kid);
        ArgumentNullException.ThrowIfNull(payload);

        var header = new JwtHeader(keysUrl, kid, JsonWebToken.HeaderType, JsonWebToken.Algorithm);
        return Sign(header, payload);
    }

    /// <summary>
    /// Подписывает полезную нагрузку без адреса набора ключей: заголовок несёт только
    /// идентификатор ключа. Так оформляются долгоживущие токены обновления, которые
    /// проверяет только сам сервер.
    /// </summary>
    /// <param name="payload">Полезная нагрузка токена.</param>
    public JsonWebToken Write<TPayload>(TPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var header = new JwtHeader(null, _signer.Kid, JsonWebToken.HeaderType, JsonWebToken.Algorithm);
        return Sign(header, payload);
    }

    private JsonWebToken Sign<TPayload>(JwtHeader header, TPayload payload)
    {
        var signingInput = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(header, ConsoleJson.Options))
            + "." + Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(payload, ConsoleJson.Options));
        var signature = _signer.Sign(Encoding.ASCII.GetBytes(signingInput));
        return new JsonWebToken(signingInput + "." + Base64Url.EncodeToString(signature), signature);
    }
}
