using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Код привязки в компактной записи JSON Web Token с подписью HMAC-SHA256: base64url
/// заголовка, точка, base64url полезной нагрузки, точка, base64url подписи. Такую же
/// запись имеет код, который сервер аккаунтов возвращает консоли после входа на странице.
/// Сборка без пакетов для JWT, подпись через порт криптографии.
/// </summary>
public sealed class LinkCodeToken
{
    /// <summary>Алгоритм подписи HMAC-SHA256.</summary>
    public const string Algorithm = "HS256";

    private readonly IConsoleHmac _hmac;
    private readonly LinkCodeKey _key;

    /// <summary>Создаёт сборщик кодов привязки над ключом сервера.</summary>
    public LinkCodeToken(IConsoleHmac hmac, LinkCodeKey key)
    {
        ArgumentNullException.ThrowIfNull(hmac);
        ArgumentNullException.ThrowIfNull(key);
        _hmac = hmac;
        _key = key;
    }

    /// <summary>Подписывает полезную нагрузку ключом сервера.</summary>
    public string Write<TPayload>(TPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var header = new LinkCodeHeader(Algorithm, JsonWebToken.HeaderType);
        var signingInput = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(header, ConsoleJson.Options))
            + "." + Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(payload, ConsoleJson.Options));
        return signingInput + "." + Base64Url.EncodeToString(Sign(signingInput));
    }

    /// <summary>
    /// Проверяет подпись кода ключом сервера. Форма кода и его содержимое не проверяются:
    /// это делает <see cref="AccountLinkCodeService"/>.
    /// </summary>
    /// <returns>true, если подпись верна; false, если код не является записью из трёх частей
    /// или подпись неверна.</returns>
    public bool Verify(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        JsonWebToken token;
        try
        {
            token = JsonWebToken.Parse(code);
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException)
        {
            return false;
        }

        return _hmac.Verify(_key.Value, Encoding.ASCII.GetBytes(token.SigningInput), token.Signature.Span);
    }

    private byte[] Sign(string signingInput) => _hmac.Sha256(_key.Value, Encoding.ASCII.GetBytes(signingInput));
}
