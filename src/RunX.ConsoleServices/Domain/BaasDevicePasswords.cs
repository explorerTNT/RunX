using System.Security.Cryptography;
using System.Text;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Пароль аккаунта устройства: 40 случайных букв и цифр, как у настоящего сервера.
/// Консоль получает его один раз при создании аккаунта устройства, на сервере остаётся
/// только хеш. Значение пароля в журнал не попадает.
/// </summary>
public static class BaasDevicePasswords
{
    /// <summary>Длина пароля в символах.</summary>
    public const int Length = 40;

    /// <summary>Длина хеша пароля в символах: SHA-256 в шестнадцатеричной записи.</summary>
    public const int HashLength = 64;

    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    // Байты от 0 до 247 делятся на длину алфавита без смещения: остальные отбрасываются.
    private const byte UnbiasedLimit = 248;

    /// <summary>Собирает новый случайный пароль из стойкого генератора.</summary>
    public static string New(IConsoleRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);

        var password = new char[Length];
        var filled = 0;
        while (filled < password.Length)
        {
            foreach (var value in random.NextBytes(Length))
            {
                if (value >= UnbiasedLimit)
                {
                    continue;
                }

                password[filled++] = Alphabet[value % Alphabet.Length];
                if (filled == password.Length)
                {
                    break;
                }
            }
        }

        return new string(password);
    }

    /// <summary>Возвращает хеш пароля для хранения: SHA-256 в шестнадцатеричной записи.</summary>
    public static string Hash(IConsoleDigest digest, string password)
    {
        ArgumentNullException.ThrowIfNull(digest);
        ArgumentNullException.ThrowIfNullOrWhiteSpace(password);
        return Convert.ToHexStringLower(digest.Sha256(Encoding.UTF8.GetBytes(password)));
    }

    /// <summary>Проверяет пароль по сохранённому хешу за постоянное время.</summary>
    public static bool Verify(IConsoleDigest digest, string password, string expectedHash)
    {
        ArgumentNullException.ThrowIfNull(digest);
        ArgumentNullException.ThrowIfNullOrWhiteSpace(password);
        if (!IsHash(expectedHash))
        {
            return false;
        }

        var actual = Convert.FromHexString(Hash(digest, password));
        var expected = Convert.FromHexString(expectedHash);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    /// <summary>true, если строка может быть хешем пароля: 64 шестнадцатеричные цифры.</summary>
    public static bool IsHash(string? value) =>
        value is { Length: HashLength } && value.All(Uri.IsHexDigit);
}
