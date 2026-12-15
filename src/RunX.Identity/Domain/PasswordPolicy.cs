using System.Text;

namespace RunX.Identity.Domain;

/// <summary>
/// Политика пароля: от 10 до 128 байт в UTF-8, пароль не совпадает с ником без учёта регистра
/// и не состоит из одного повторённого символа. Правил обязательного состава нет.
/// </summary>
public static class PasswordPolicy
{
    /// <summary>Минимальная длина пароля в байтах UTF-8.</summary>
    public const int MinBytes = 10;

    /// <summary>Максимальная длина пароля в байтах UTF-8.</summary>
    public const int MaxBytes = 128;

    /// <summary>Проверяет пароль по политике. null, если пароль принят, иначе <see cref="IdentityError.WeakPassword"/>.</summary>
    /// <param name="password">Проверяемый пароль. В журнал не записывать.</param>
    /// <param name="nickname">Ник аккаунта, с которым сравнивается пароль.</param>
    public static IdentityError? Validate(string? password, Nickname nickname)
    {
        // Длина считается в байтах UTF-8, а не в символах: хешируется именно байтовая запись.
        var length = password is null ? 0 : Encoding.UTF8.GetByteCount(password);
        if (length is < MinBytes or > MaxBytes)
        {
            return IdentityError.WeakPassword;
        }

        if (IsSingleRepeatedCharacter(password!))
        {
            return IdentityError.WeakPassword;
        }

        return MatchesNickname(password!, nickname) ? IdentityError.WeakPassword : null;
    }

    /// <summary>true, если пароль принят политикой.</summary>
    public static bool IsAcceptable(string? password, Nickname nickname) => Validate(password, nickname) is null;

    // Пароль из одного повторённого символа («aaaaaaaaaaaa») угадывается перебором 256 вариантов.
    private static bool IsSingleRepeatedCharacter(string password)
    {
        foreach (var character in password)
        {
            if (character != password[0])
            {
                return false;
            }
        }

        return true;
    }

    // Сравнение идёт с обеими формами ника: с показанной и нормализованной.
    private static bool MatchesNickname(string password, Nickname nickname)
    {
        if (nickname.IsEmpty)
        {
            return false;
        }

        return string.Equals(password, nickname.Normalized, StringComparison.OrdinalIgnoreCase)
            || string.Equals(password, nickname.Display, StringComparison.OrdinalIgnoreCase);
    }
}
