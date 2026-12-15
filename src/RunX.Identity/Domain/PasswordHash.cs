using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace RunX.Identity.Domain;

/// <summary>
/// Хеш пароля в формате PHC: <c>$алгоритм$параметры$соль$хеш</c>, соль и хеш в base64url без
/// дополнения. Параметры записаны в строке, поэтому проверка берёт их оттуда, и число итераций
/// повышается без смены формата.
/// </summary>
/// <remarks>
/// Новый хеш создаёт только хешировщик (<see cref="Ports.IPasswordHasher"/>) через внутреннюю
/// фабрику. Из строки хеш читается методом <see cref="Parse"/>, который принимает только
/// правильно оформленную строку. <see cref="ToString"/> секрет не раскрывает: строку хеша
/// отдаёт только <see cref="ToPhcString"/>, и её нельзя писать в журнал.
/// </remarks>
public sealed class PasswordHash : IEquatable<PasswordHash>
{
    /// <summary>Максимальная длина строки хеша: защита от испорченных записей в хранилище.</summary>
    private const int MaxLength = 1024;

    private readonly string _phcString;

    private PasswordHash(
        string phcString,
        string algorithm,
        IReadOnlyDictionary<string, string> parameters,
        byte[] salt,
        byte[] hash)
    {
        _phcString = phcString;
        Algorithm = algorithm;
        Parameters = parameters;
        Salt = salt;
        Hash = hash;
    }

    /// <summary>Идентификатор алгоритма, например <c>pbkdf2-sha256</c>.</summary>
    public string Algorithm { get; }

    /// <summary>Параметры алгоритма, как записаны в строке.</summary>
    public IReadOnlyDictionary<string, string> Parameters { get; }

    /// <summary>Соль.</summary>
    public ReadOnlyMemory<byte> Salt { get; }

    /// <summary>Результат хеширования (ключ).</summary>
    public ReadOnlyMemory<byte> Hash { get; }

    /// <summary>Число итераций из параметра <c>i</c> или null, если параметра нет или он не число.</summary>
    public int? Iterations =>
        Parameters.TryGetValue("i", out var value)
        && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var iterations)
            ? iterations
            : null;

    /// <summary>Собирает хеш из частей. Вызывается только хешировщиком.</summary>
    internal static PasswordHash Create(
        string algorithm,
        IReadOnlyDictionary<string, string> parameters,
        ReadOnlyMemory<byte> salt,
        ReadOnlyMemory<byte> hash)
    {
        ArgumentNullException.ThrowIfNull(algorithm);
        ArgumentNullException.ThrowIfNull(parameters);

        // Параметры идут в порядке имён, чтобы одна и та же запись всегда давала одну строку.
        var builder = new StringBuilder();
        builder.Append('$').Append(algorithm).Append('$');
        foreach (var name in parameters.Keys.OrderBy(key => key, StringComparer.Ordinal))
        {
            if (builder[^1] != '$')
            {
                builder.Append(',');
            }

            builder.Append(name).Append('=').Append(parameters[name]);
        }

        builder.Append('$').Append(Base64Url.EncodeToString(salt.Span));
        builder.Append('$').Append(Base64Url.EncodeToString(hash.Span));

        // Собранная строка проходит тот же разбор, что и строка из хранилища.
        return Parse(builder.ToString());
    }

    /// <summary>Разбирает строку хеша в формате PHC.</summary>
    /// <exception cref="FormatException">Строка испорчена или не в формате PHC.</exception>
    public static PasswordHash Parse(string value) =>
        TryParse(value, out var hash)
            ? hash
            : throw new FormatException("Строка хеша пароля не в формате PHC.");

    /// <summary>
    /// Разбирает строку хеша в формате PHC. Отклоняет пустые поля, неизвестные символы,
    /// повторяющиеся параметры и неканоническую base64url-запись.
    /// </summary>
    public static bool TryParse(string? value, [NotNullWhen(true)] out PasswordHash? hash)
    {
        hash = null;
        if (value is null || value.Length is 0 or > MaxLength || value[0] != '$')
        {
            return false;
        }

        // Перед первым знаком $ текста нет, за ним ровно четыре непустых поля.
        var fields = value.Split('$');
        if (fields.Length != 5 || fields[0].Length != 0)
        {
            return false;
        }

        var algorithm = fields[1];
        if (!IsIdentifier(algorithm) || !TryParseParameters(fields[2], out var parameters))
        {
            return false;
        }

        if (!TryDecode(fields[3], out var salt) || !TryDecode(fields[4], out var hashBytes))
        {
            return false;
        }

        hash = new PasswordHash(value, algorithm, parameters, salt, hashBytes);
        return true;
    }

    /// <summary>Возвращает строку хеша для хранения. Секрет: в журнал не записывать.</summary>
    public string ToPhcString() => _phcString;

    /// <summary>Не раскрывает хеш: только алгоритм.</summary>
    public override string ToString() => "<password hash " + Algorithm + ">";

    /// <inheritdoc />
    public bool Equals(PasswordHash? other) =>
        other is not null && string.Equals(_phcString, other._phcString, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as PasswordHash);

    /// <inheritdoc />
    public override int GetHashCode() =>
        string.GetHashCode(_phcString, StringComparison.Ordinal);

    // Идентификатор или имя параметра: строчные латинские буквы, цифры и дефис.
    private static bool IsIdentifier(string value) =>
        value.Length is >= 1 and <= 32
        && value.All(character => character is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    private static bool TryParseParameters(string text, out Dictionary<string, string> parameters)
    {
        parameters = [];
        foreach (var item in text.Split(','))
        {
            var separator = item.IndexOf('=');
            if (separator <= 0)
            {
                return false;
            }

            var name = item[..separator];
            var value = item[(separator + 1)..];
            var isValueAllowed = value.Length is >= 1 and <= 64
                && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '/' or '+' or '.' or '-');
            if (!IsIdentifier(name) || !isValueAllowed || !parameters.TryAdd(name, value))
            {
                return false;
            }
        }

        return true;
    }

    // Декодирует base64url без дополнения и требует канонической записи: повторная кодировка
    // обязана совпасть, иначе одна соль получит несколько разных записей в хранилище.
    // Декодер библиотеки бросает исключение на некоторых неисправных строках, поэтому метод
    // ловит его и отвечает false.
    private static bool TryDecode(string text, out byte[] bytes)
    {
        bytes = [];
        if (text.Length == 0 || !text.All(IsBase64UrlCharacter))
        {
            return false;
        }

        var buffer = new byte[text.Length * 3 / 4 + 1];
        int written;
        try
        {
            if (!Base64Url.TryDecodeFromChars(text, buffer, out written))
            {
                return false;
            }
        }
        catch (FormatException)
        {
            return false;
        }

        var canonical = Base64Url.EncodeToString(buffer.AsSpan(0, written));
        if (!canonical.AsSpan().SequenceEqual(text))
        {
            return false;
        }

        bytes = buffer[..written];
        return true;
    }

    // Алфавит base64url без знака дополнения.
    private static bool IsBase64UrlCharacter(char character) =>
        char.IsAsciiLetterOrDigit(character) || character is '_' or '-';
}
