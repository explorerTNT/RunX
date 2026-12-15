namespace RunX.Identity.Domain;

/// <summary>
/// Игровой ник аккаунта RunX: от 3 до 16 символов, латинские буквы, цифры и знак подчёркивания.
/// Хранит форму для показа (как ввёл пользователь) и нормализованную форму (строчными буквами),
/// по которой идёт поиск, хранение и сравнение без учёта регистра.
/// </summary>
public readonly struct Nickname : IEquatable<Nickname>
{
    /// <summary>Минимальная длина ника в символах.</summary>
    public const int MinLength = 3;

    /// <summary>Максимальная длина ника в символах.</summary>
    public const int MaxLength = 16;

    private readonly string? _display;
    private readonly string? _normalized;

    private Nickname(string display, string normalized)
    {
        _display = display;
        _normalized = normalized;
    }

    /// <summary>Ник в форме для показа: как ввёл пользователь.</summary>
    public string Display => _display ?? string.Empty;

    /// <summary>Нормализованная форма: строчные латинские буквы. По ней ищут и сравнивают.</summary>
    public string Normalized => _normalized ?? string.Empty;

    /// <summary>true, если ник не задан (значение по умолчанию).</summary>
    public bool IsEmpty => _display is null;

    /// <summary>Создаёт ник из строки после проверки и нормализации.</summary>
    /// <exception cref="FormatException">Строка не проходит правила ника.</exception>
    public static Nickname Create(string value)
    {
        if (!TryCreate(value, out var nickname))
        {
            throw new FormatException(
                $"Ник не прошёл проверку: нужно от {MinLength} до {MaxLength} латинских букв, цифр или знаков подчёркивания.");
        }

        return nickname;
    }

    /// <summary>
    /// Проверяет строку по правилам ника и создаёт ник. Пробелы и другие символы вне
    /// допустимого набора не обрезаются и не заменяются: такой ник отклоняется.
    /// </summary>
    public static bool TryCreate(string? value, out Nickname nickname)
    {
        nickname = default;
        if (value is null || value.Length is < MinLength or > MaxLength)
        {
            return false;
        }

        foreach (var character in value)
        {
            if (!IsAllowed(character))
            {
                return false;
            }
        }

        nickname = new Nickname(value, value.ToLowerInvariant());
        return true;
    }

    /// <summary>Сравнивает ники по нормализованной форме, без учёта регистра.</summary>
    public bool Equals(Nickname other) =>
        string.Equals(Normalized, other.Normalized, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is Nickname other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() =>
        string.GetHashCode(Normalized, StringComparison.Ordinal);

    /// <summary>Ники равны без учёта регистра.</summary>
    public static bool operator ==(Nickname left, Nickname right) => left.Equals(right);

    /// <summary>Ники различаются без учёта регистра.</summary>
    public static bool operator !=(Nickname left, Nickname right) => !left.Equals(right);

    /// <summary>Возвращает форму для показа.</summary>
    public override string ToString() => Display;

    // Допустимы только ASCII-буквы, цифры и знак подчёркивания: кириллица «под видом» латиницы не проходит.
    private static bool IsAllowed(char character) =>
        character is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_';
}
