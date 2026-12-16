using System.Text.Json;
using System.Text.Json.Serialization;
using RunX.Identity.Domain;

namespace RunX.ConsoleServices.Domain;

/// <summary>Сведения об аккаунте RunX, которые несут токены сервера аккаунтов.</summary>
/// <param name="AccountId">Внутренний идентификатор аккаунта RunX.</param>
/// <param name="NintendoAccountId">Идентификатор аккаунта для консоли (NaID): поле <c>sub</c>.</param>
/// <param name="ClientId">Идентификатор клиента OAuth из запроса авторизации: поле <c>aud</c>.</param>
/// <param name="Nonce">Значение <c>nonce</c> из запроса авторизации или null.</param>
public sealed record AccountTokenSubject(AccountId AccountId, string NintendoAccountId, string ClientId, string? Nonce)
{
    /// <summary>Имя поля с внутренним идентификатором аккаунта RunX.</summary>
    public const string AccountIdClaim = "runx:aid";

    /// <summary>
    /// Разбирает субъект из полезной нагрузки токена без проверки подписи. Полезная
    /// нагрузка консоли в журнал не попадает.
    /// </summary>
    /// <exception cref="FormatException">В полезной нагрузке нет нужных полей или они неверны.</exception>
    public static AccountTokenSubject FromPayload(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Полезная нагрузка токена не является объектом.");
        }

        string account, subject, audience;
        string? nonce;
        try
        {
            account = RequiredString(payload, AccountIdClaim);
            subject = RequiredString(payload, "sub");
            audience = RequiredString(payload, "aud");
            nonce = payload.TryGetProperty("nonce", out var nonceValue) && nonceValue.ValueKind == JsonValueKind.String
                ? nonceValue.GetString()
                : null;
        }
        catch (Exception exception) when (exception is KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new FormatException("В полезной нагрузке токена нет сведений об аккаунте.", exception);
        }

        if (!ulong.TryParse(account, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var value)
            || value == 0
            || !ConsoleAccountIds.IsConsoleId(subject))
        {
            throw new FormatException("Сведения об аккаунте в токене неверны.");
        }

        return new AccountTokenSubject(new AccountId(value), subject, audience, nonce);
    }

    /// <summary>Внутренний идентификатор аккаунта: 16 шестнадцатеричных цифр.</summary>
    public string AccountIdHex => AccountId.Value.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);

    private static string RequiredString(JsonElement payload, string name) =>
        payload.GetProperty(name) is { ValueKind: JsonValueKind.String } value && !string.IsNullOrEmpty(value.GetString())
            ? value.GetString()!
            : throw new FormatException($"Поле {name} не является непустой строкой.");
}
