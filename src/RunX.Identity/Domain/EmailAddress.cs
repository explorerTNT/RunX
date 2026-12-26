using System.Net.Mail;

namespace RunX.Identity.Domain;

/// <summary>
/// Адрес электронной почты аккаунта RunX: до 254 знаков, без пробелов, в виде «локальная часть@домен»,
/// без отображаемого имени. Хранит форму для показа (как ввёл пользователь, без пробелов по краям)
/// и нормализованную форму (строчными буквами) для сравнения. Уникальность адреса пока не проверяется.
/// </summary>
public readonly struct EmailAddress : IEquatable<EmailAddress>
{
    /// <summary>Наибольшая длина адреса в знаках (RFC 5321).</summary>
    public const int MaxLength = 254;

    private readonly string? _display;

    private EmailAddress(string display)
    {
        _display = display;
    }

    /// <summary>Адрес в форме для показа: как ввёл пользователь, без пробелов по краям.</summary>
    public string Display => _display ?? string.Empty;

    /// <summary>Нормализованная форма: строчными буквами. По ней сравнивают адреса.</summary>
    public string Normalized => Display.ToLowerInvariant();

    /// <summary>true, если адрес не задан (значение по умолчанию).</summary>
    public bool IsEmpty => _display is null;

    /// <summary>
    /// Проверяет строку и создаёт адрес. Пробелы по краям снимаются, остальное должно быть
    /// ровно адресом: отображаемое имя, пробелы внутри, список адресов и адрес длиннее
    /// <see cref="MaxLength"/> не проходят.
    /// </summary>
    public static bool TryCreate(string? value, out EmailAddress email)
    {
        email = default;
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > MaxLength
            || trimmed.Any(character => char.IsWhiteSpace(character) || character is ',' or ';')
            || trimmed.Count(character => character == '@') != 1)
        {
            return false;
        }

        // MailAddress разбирает и «Имя <адрес>»: годится только строка, равная самому адресу.
        if (!MailAddress.TryCreate(trimmed, out var address)
            || !string.Equals(address.Address, trimmed, StringComparison.Ordinal))
        {
            return false;
        }

        email = new EmailAddress(trimmed);
        return true;
    }

    /// <summary>Сравнивает адреса по нормализованной форме, без учёта регистра.</summary>
    public bool Equals(EmailAddress other) =>
        string.Equals(Normalized, other.Normalized, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is EmailAddress other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() =>
        string.GetHashCode(Normalized, StringComparison.Ordinal);

    /// <summary>Адресы равны без учёта регистра.</summary>
    public static bool operator ==(EmailAddress left, EmailAddress right) => left.Equals(right);

    /// <summary>Адреса различаются.</summary>
    public static bool operator !=(EmailAddress left, EmailAddress right) => !left.Equals(right);

    /// <summary>Возвращает форму для показа.</summary>
    public override string ToString() => Display;
}
