using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Подписанный токен в компактной записи JSON Web Token: base64url заголовка, точка,
/// base64url полезной нагрузки, точка, base64url подписи RS256.
/// </summary>
/// <remarks>
/// Значение токена в журнал не попадает, <see cref="ToString"/> выводит только длину.
/// Заголовок и полезная нагрузка разбираются по требованию.
/// </remarks>
public sealed class JsonWebToken
{
    /// <summary>Тип токена в заголовке.</summary>
    public const string HeaderType = "JWT";

    /// <summary>Алгоритм подписи RSASSA-PKCS1-v1_5 с SHA-256.</summary>
    public const string Algorithm = "RS256";

    private const char Separator = '.';

    /// <summary>Создаёт токен из компактной записи и подписи.</summary>
    public JsonWebToken(string compact, ReadOnlySpan<byte> signature)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(compact);

        var firstSeparator = compact.IndexOf(Separator);
        var secondSeparator = compact.IndexOf(Separator, firstSeparator + 1);
        if (firstSeparator <= 0
            || secondSeparator <= firstSeparator + 1
            || secondSeparator == compact.Length - 1
            || compact.IndexOf(Separator, secondSeparator + 1) >= 0)
        {
            throw new ArgumentException("Токен состоит из трёх частей, разделённых точками.", nameof(compact));
        }

        Compact = compact;
        SigningInput = compact[..secondSeparator];
        Signature = signature.ToArray();
    }

    /// <summary>Компактная запись токена: три части, разделённые точками.</summary>
    public string Compact { get; }

    /// <summary>Подписанные байты в текстовом виде: заголовок и полезная нагрузка с точкой между ними.</summary>
    public string SigningInput { get; }

    /// <summary>Подпись RS256.</summary>
    public ReadOnlyMemory<byte> Signature { get; }

    /// <summary>Заголовок токена: <c>jku</c>, <c>kid</c>, <c>typ</c>, <c>alg</c>.</summary>
    public JsonElement Header => Read(0);

    /// <summary>Полезная нагрузка токена.</summary>
    public JsonElement Payload => Read(1);

    /// <summary>Не выводит токен.</summary>
    public override string ToString() => $"JsonWebToken {{ Length = {Compact.Length} }}";

    /// <summary>
    /// Разбирает токен, полученный от консоли: три части в base64url. Подпись не
    /// проверяется: содержимое заголовка и полезной нагрузки тоже не проверяется.
    /// </summary>
    /// <exception cref="FormatException">Строка не является токеном из трёх частей или подпись не в base64url.</exception>
    public static JsonWebToken Parse(string compact)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(compact);

        JsonWebToken token;
        try
        {
            token = new JsonWebToken(compact, []);
        }
        catch (ArgumentException exception)
        {
            throw new FormatException("Токен состоит из трёх частей, разделённых точками.", exception);
        }

        var signaturePart = compact[(token.SigningInput.Length + 1)..];
        byte[] signature;
        try
        {
            signature = Base64Url.DecodeFromChars(signaturePart);
        }
        catch (FormatException exception)
        {
            throw new FormatException("Подпись токена не является записью base64url.", exception);
        }

        return new JsonWebToken(compact, signature);
    }

    private JsonElement Read(int part)
    {
        var separator = SigningInput.IndexOf(Separator);
        var encoded = part == 0 ? SigningInput[..separator] : SigningInput[(separator + 1)..];
        using var document = JsonDocument.Parse(Base64Url.DecodeFromChars(encoded));
        return document.RootElement.Clone();
    }
}
