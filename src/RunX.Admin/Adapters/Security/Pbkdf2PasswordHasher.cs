using System.Globalization;
using System.Security.Cryptography;
using RunX.Admin.Ports;

namespace RunX.Admin.Adapters.Security;

/// <summary>
/// Хеш пароля PBKDF2-HMAC-SHA256 из стандартной библиотеки. Формат записи:
/// <c>pbkdf2-sha256$итерации$соль$хеш</c>, соль и хеш в Base64. Хеш сравнивается
/// за постоянное время, число итераций ниже минимума не принимается, чтобы хеш нельзя
/// было подменить на слабый.
/// </summary>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    /// <summary>Имя алгоритма в закодированном хеше.</summary>
    public const string Algorithm = "pbkdf2-sha256";

    /// <summary>Наименьшее число итераций, при котором хеш ещё принимается для проверки. Нужен для хешей, созданных раньше.</summary>
    public const int MinIterations = 210_000;

    /// <summary>Число итераций для новых хешей: рекомендация OWASP 2023 для PBKDF2-HMAC-SHA256.</summary>
    public const int DefaultIterations = 600_000;

    /// <summary>Максимум итераций: защита от хеша с разорительным числом итераций.</summary>
    public const int MaxIterations = 10_000_000;

    /// <summary>Длина случайной соли в байтах.</summary>
    public const int SaltSize = 16;

    /// <summary>Длина хеша в байтах.</summary>
    public const int HashSize = 32;

    // Фиктивный хеш для выравнивания времени при неизвестном имени. Считается один раз
    // при первом обращении, а не при каждом запросе: PBKDF2 на 210 000 итераций дорогой.
    private readonly Lazy<string> _unknownUserHash;
    private readonly int _iterations;

    /// <summary>Создаёт хешера с числом итераций для новых хешей не ниже <see cref="MinIterations"/>.</summary>
    public Pbkdf2PasswordHasher(int iterations = DefaultIterations)
    {
        if (iterations is < MinIterations or > MaxIterations)
        {
            throw new ArgumentOutOfRangeException(nameof(iterations), $"Число итераций должно быть от {MinIterations} до {MaxIterations}.");
        }

        _iterations = iterations;
        _unknownUserHash = new Lazy<string>(() => Hash("runx-admin-unknown-user"), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <inheritdoc />
    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, _iterations, HashAlgorithmName.SHA256, HashSize);
        return string.Join(
            '$',
            Algorithm,
            _iterations.ToString(CultureInfo.InvariantCulture),
            Convert.ToBase64String(salt),
            Convert.ToBase64String(hash));
    }

    /// <inheritdoc />
    public bool Verify(string encodedHash, string password)
    {
        ArgumentNullException.ThrowIfNull(encodedHash);
        ArgumentNullException.ThrowIfNull(password);

        if (!TryParse(encodedHash, out var iterations, out var salt, out var hash))
        {
            return false;
        }

        var computed = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, hash.Length);
        return CryptographicOperations.FixedTimeEquals(computed, hash);
    }

    /// <inheritdoc />
    public bool IsValid(string encodedHash) => TryParse(encodedHash, out _, out _, out _);

    /// <inheritdoc />
    public bool VerifyUnknown(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        Verify(_unknownUserHash.Value, password);
        return false;
    }

    // Разбирает запись и отбрасивает всё, что не соответствует формату или минимумам.
    private static bool TryParse(string encoded, out int iterations, out byte[] salt, out byte[] hash)
    {
        iterations = 0;
        salt = [];
        hash = [];

        if (string.IsNullOrWhiteSpace(encoded))
        {
            return false;
        }

        var parts = encoded.Split('$');
        if (parts.Length != 4 || !string.Equals(parts[0], Algorithm, StringComparison.Ordinal))
        {
            return false;
        }

        if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out iterations)
            || iterations < MinIterations
            || iterations > MaxIterations)
        {
            return false;
        }

        try
        {
            salt = Convert.FromBase64String(parts[2]);
            hash = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        return salt.Length >= SaltSize && hash.Length >= SaltSize;
    }
}
