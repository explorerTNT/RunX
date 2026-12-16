using System.Text;
using System.Text.Json;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Чтение токенов сервера аккаунтов, полученных от консоли. Короткоживущие токены
/// (доступа и идентификатор) разбираются без проверки подписи: по ним профиль и привязка
/// находят аккаунт. Долгоживущие токены (обновления и сессии) проверяются по подписи
/// и сроку: их RunX выдаёт сам и хранить ничего не нужно.
/// </summary>
public sealed class AccountTokenReader
{
    private readonly ITokenSigner _signer;
    private readonly IConsoleDigest _digest;
    private readonly TimeProvider _clock;

    /// <summary>Создаёт читатель токенов над ключом подписи модуля.</summary>
    public AccountTokenReader(ITokenSigner signer, IConsoleDigest digest, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(signer);
        ArgumentNullException.ThrowIfNull(digest);
        ArgumentNullException.ThrowIfNull(clock);
        _signer = signer;
        _digest = digest;
        _clock = clock;
    }

    /// <summary>
    /// Разбирает токен доступа или идентификатор без проверки подписи и срока: только
    /// полезная нагрузка. Значение токена в журнал не попадает.
    /// </summary>
    /// <exception cref="FormatException">Токен не разбирается или не содержит сведений об аккаунте.</exception>
    public AccountTokenSubject ReadUnverified(string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return CheckSubject(AccountTokenSubject.FromPayload(Parse(token).Payload));
    }

    /// <summary>
    /// Проверяет подпись токена ключом модуля, его срок и тип, затем разбирает.
    /// Чужой токен (выдан настоящим сервером) подписи не проходит.
    /// </summary>
    /// <exception cref="FormatException">Подпись, срок или тип неверны либо токен не разбирается.</exception>
    public AccountTokenSubject ReadVerified(string token, string expectedType)
    {
        ArgumentNullException.ThrowIfNull(token);
        ArgumentException.ThrowIfNullOrEmpty(expectedType);

        var parsed = Parse(token);
        if (StringProperty(parsed.Header, "alg") != JsonWebToken.Algorithm
            || !_signer.Verify(Encoding.ASCII.GetBytes(parsed.SigningInput), parsed.Signature.Span))
        {
            throw new FormatException("Подпись токена неверна.");
        }

        var payload = parsed.Payload;
        if (StringProperty(payload, "typ") != expectedType
            || !payload.TryGetProperty("exp", out var expires) || !expires.TryGetInt64(out var expiresAt)
            || expiresAt <= _clock.GetUtcNow().ToUnixTimeSeconds())
        {
            throw new FormatException("Срок или тип токена неверен.");
        }

        return CheckSubject(AccountTokenSubject.FromPayload(payload));
    }

    // Ошибки разбора не несут содержимого токена.
    private static JsonWebToken Parse(string token)
    {
        try
        {
            return JsonWebToken.Parse(token);
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            throw new FormatException("Токен не разбирается.", exception);
        }
    }

    private static string StringProperty(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.String
            || value.GetString() is not { Length: > 0 } text)
        {
            throw new FormatException("В токене нет нужных полей.");
        }

        return text;
    }

    // Идентификатор для консоли обязан совпадать с выведенным из аккаунта: иначе полезная нагрузка подделана.
    private AccountTokenSubject CheckSubject(AccountTokenSubject subject)
    {
        var expected = ConsoleAccountIds.NintendoAccountId(subject.AccountId, _digest);
        if (!string.Equals(expected, subject.NintendoAccountId, StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException("Идентификатор аккаунта в токене не совпадает с аккаунтом.");
        }

        return subject;
    }
}
