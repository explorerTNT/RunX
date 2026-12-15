using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;

namespace RunX.Identity.Domain;

/// <summary>
/// Секрет доступа клиента: 32 случайных байта в кодировке base64url с префиксом вида сессии
/// (<c>u.</c> для входа по паролю, <c>d.</c> для входа по ключу устройства). Выдаётся клиенту
/// один раз, на сервере хранится только его хеш.
/// </summary>
/// <remarks>
/// <see cref="ToString"/> секрет не раскрывает. Строка секрета доступна только через
/// <see cref="Value"/> и предназначена для отправки клиенту и хеширования, но не для журнала.
/// </remarks>
public sealed class AccessToken : IEquatable<AccessToken>
{
    /// <summary>Размер секрета в байтах.</summary>
    public const int SecretSize = 32;

    /// <summary>Длина строки токена: префикс из двух символов и base64url-запись без дополнения.</summary>
    public const int Length = 2 + (4 * SecretSize + 2) / 3;

    private AccessToken(SessionKind kind, string value)
    {
        Kind = kind;
        Value = value;
    }

    /// <summary>Вид сессии, для которой выдан токен.</summary>
    public SessionKind Kind { get; }

    /// <summary>Секрет целиком, в том виде, в каком он уходит клиенту. В журнал не записывать.</summary>
    public string Value { get; }

    /// <summary>Префикс строки токена для вида сессии.</summary>
    public static string Prefix(SessionKind kind) =>
        kind switch
        {
            SessionKind.User => "u.",
            SessionKind.Device => "d.",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

    /// <summary>Создаёт токен из случайных байтов. Байты обязаны быть получены от стойкого генератора.</summary>
    public static AccessToken FromSecret(SessionKind kind, ReadOnlyMemory<byte> secret)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (secret.Length != SecretSize)
        {
            throw new ArgumentException($"Секрет токена состоит из {SecretSize} байт.", nameof(secret));
        }

        return new AccessToken(kind, Prefix(kind) + Base64Url.EncodeToString(secret.Span));
    }

    /// <summary>Разбирает строку токена.</summary>
    /// <exception cref="FormatException">Строка не является токеном доступа.</exception>
    public static AccessToken Parse(string value) =>
        TryParse(value, out var token)
            ? token
            : throw new FormatException("Строка не является токеном доступа.");

    /// <summary>
    /// Разбирает строку токена: префикс вида, точка и каноническая base64url-запись 32 байт.
    /// </summary>
    public static bool TryParse(string? value, [NotNullWhen(true)] out AccessToken? token)
    {
        token = null;
        if (value is null || value.Length != Length || value[1] != '.')
        {
            return false;
        }

        SessionKind? kind = value[0] switch
        {
            'u' => SessionKind.User,
            'd' => SessionKind.Device,
            _ => null,
        };
        if (kind is null)
        {
            return false;
        }

        var secret = value.AsSpan(2);
        if (!IsBase64Url(secret))
        {
            return false;
        }

        Span<byte> bytes = stackalloc byte[SecretSize];
        int written;
        try
        {
            // Декодер библиотеки бросает исключение на некоторых неисправных строках: это тоже отказ.
            if (!Base64Url.TryDecodeFromChars(secret, bytes, out written))
            {
                return false;
            }
        }
        catch (FormatException)
        {
            return false;
        }

        if (written != SecretSize)
        {
            return false;
        }

        // Каноническая запись: у одной и той же тайны не должно быть двух разных строк,
        // иначе их хеши разойдутся.
        var canonical = Base64Url.EncodeToString(bytes);
        if (!canonical.AsSpan().SequenceEqual(secret))
        {
            return false;
        }

        token = new AccessToken(kind.Value, value);
        return true;
    }

    // Алфавит base64url без знака дополнения.
    private static bool IsBase64Url(ReadOnlySpan<char> value)
    {
        foreach (var character in value)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character is not ('_' or '-'))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public bool Equals(AccessToken? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as AccessToken);

    /// <inheritdoc />
    public override int GetHashCode() => string.GetHashCode(Value, StringComparison.Ordinal);

    /// <summary>Не раскрывает секрет: только вид сессии.</summary>
    public override string ToString() => "<access token " + Kind + ">";
}
