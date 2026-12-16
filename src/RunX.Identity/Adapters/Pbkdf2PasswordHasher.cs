using System.Globalization;
using System.Security.Cryptography;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.Identity.Adapters;

/// <summary>
/// Хеш пароля PBKDF2-HMAC-SHA256 из стандартной библиотеки. Параметры (число итераций, длина
/// соли и ключа) берутся из настроек и записываются в строку хеша, поэтому проверка читает
/// их из строки, и число итераций повышается без смены формата.
/// </summary>
/// <remarks>
/// Вычисление синхронное: у PBKDF2 в стандартной библиотеке нет асинхронной формы.
/// Асинхронная сигнатура порта остаётся, чтобы реализация могла вынести вычисление
/// или обратиться к внешнему сервису.
/// </remarks>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    /// <summary>Идентификатор алгоритма в строке хеша.</summary>
    public const string Algorithm = "pbkdf2-sha256";

    /// <summary>Имя параметра числа итераций в строке хеша.</summary>
    public const string IterationsParameter = "i";

    private const int MaxComponentLength = 1024;

    private readonly int _iterations;
    private readonly int _saltLength;
    private readonly int _keyLength;

    /// <summary>Создаёт хешировщик с параметрами из настроек Identity.</summary>
    public Pbkdf2PasswordHasher(IdentityOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.EnsureValid();

        _iterations = options.PasswordIterations;
        _saltLength = options.PasswordSaltLength;
        _keyLength = options.PasswordKeyLength;
    }

    /// <summary>Создаёт хешировщик с параметрами по умолчанию из <see cref="IdentityOptions"/>.</summary>
    public Pbkdf2PasswordHasher()
        : this(new IdentityOptions())
    {
    }

    /// <summary>Число итераций для новых хешей.</summary>
    public int Iterations => _iterations;

    /// <summary>Длина соли для новых хешей в байтах.</summary>
    public int SaltLength => _saltLength;

    /// <summary>Длина ключа для новых хешей в байтах.</summary>
    public int KeyLength => _keyLength;

    /// <inheritdoc />
    public ValueTask<PasswordHash> HashAsync(string password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(password);
        cancellationToken.ThrowIfCancellationRequested();

        var salt = RandomNumberGenerator.GetBytes(_saltLength);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, _iterations, HashAlgorithmName.SHA256, _keyLength);
        var parameters = new Dictionary<string, string>
        {
            [IterationsParameter] = _iterations.ToString(CultureInfo.InvariantCulture),
        };
        return new ValueTask<PasswordHash>(PasswordHash.Create(Algorithm, parameters, salt, key));
    }

    /// <inheritdoc />
    public ValueTask<bool> VerifyAsync(string password, PasswordHash hash, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(password);
        ArgumentNullException.ThrowIfNull(hash);
        cancellationToken.ThrowIfCancellationRequested();

        // Параметры берутся из строки хеша. Чужой алгоритм или испорченная запись дают false без исключений.
        if (!IsSupported(hash))
        {
            return new ValueTask<bool>(false);
        }

        // Ключ короче настроенной длины означает обрезанную запись: без этой проверки ключ вывелся бы
        // ровно той же длины и совпал с обрезанным хешем, если отброшенный символ был каноническим.
        if (hash.Hash.Length < _keyLength)
        {
            return new ValueTask<bool>(false);
        }

        var computed = Rfc2898DeriveBytes.Pbkdf2(
            password, hash.Salt.Span, hash.Iterations!.Value, HashAlgorithmName.SHA256, hash.Hash.Length);
        var matches = CryptographicOperations.FixedTimeEquals(computed, hash.Hash.Span);
        CryptographicOperations.ZeroMemory(computed);
        return new ValueTask<bool>(matches);
    }

    /// <inheritdoc />
    public ValueTask<bool> IsOutdatedAsync(PasswordHash hash, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(hash);
        cancellationToken.ThrowIfCancellationRequested();

        // Устарел хеш слабее текущих параметров: другой алгоритм, меньше итераций, короче соль или ключ.
        var outdated = !IsSupported(hash)
            || hash.Iterations!.Value < _iterations
            || hash.Salt.Length < _saltLength
            || hash.Hash.Length < _keyLength;
        return new ValueTask<bool>(outdated);
    }

    // Хеш пригоден для PBKDF2: наш алгоритм, итерации в разумных пределах (защита от зависания на испорченной записи), непустые соль и ключ.
    private static bool IsSupported(PasswordHash hash) =>
        hash.Algorithm == Algorithm
        && hash.Iterations is >= 1 and <= IdentityOptions.MaxPasswordIterations
        && !hash.Salt.IsEmpty
        && hash.Hash.Length is >= 1 and <= MaxComponentLength;
}
