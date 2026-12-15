namespace RunX.Identity.Domain;

/// <summary>
/// Настройки Identity: срок сессии, интервал обновления времени активности и параметры
/// хеша пароля. Экземпляр неизменяемый, значения задаются при создании.
/// </summary>
public sealed class IdentityOptions
{
    /// <summary>Срок сессии по умолчанию: 30 суток.</summary>
    public static readonly TimeSpan DefaultSessionLifetime = TimeSpan.FromDays(30);

    /// <summary>Интервал обновления времени активности по умолчанию.</summary>
    public static readonly TimeSpan DefaultActivityUpdateInterval = TimeSpan.FromMinutes(5);

    /// <summary>Число итераций PBKDF2 по умолчанию.</summary>
    public const int DefaultPasswordIterations = 600_000;

    /// <summary>Длина соли по умолчанию в байтах.</summary>
    public const int DefaultPasswordSaltLength = 16;

    /// <summary>Длина ключа по умолчанию в байтах.</summary>
    public const int DefaultPasswordKeyLength = 32;

    /// <summary>Нижняя допустимая граница числа итераций: защита от слабой настройки.</summary>
    public const int MinPasswordIterations = 10_000;

    /// <summary>Верхняя допустимая граница числа итераций: защита от зависания проверки.</summary>
    public const int MaxPasswordIterations = 10_000_000;

    /// <summary>Нижняя допустимая граница длины соли в байтах.</summary>
    public const int MinPasswordSaltLength = 16;

    /// <summary>Нижняя допустимая граница длины ключа в байтах.</summary>
    public const int MinPasswordKeyLength = 16;

    /// <summary>Срок действия сессии с момента входа. Токены обновления в MVP отсутствуют.</summary>
    public TimeSpan SessionLifetime { get; init; } = DefaultSessionLifetime;

    /// <summary>
    /// Минимальный интервал между записями времени последней активности сессии:
    /// проверка токена обновляет время не чаще, чем раз в этот интервал.
    /// </summary>
    public TimeSpan ActivityUpdateInterval { get; init; } = DefaultActivityUpdateInterval;

    /// <summary>Число итераций PBKDF2-HMAC-SHA256 для новых хешей.</summary>
    public int PasswordIterations { get; init; } = DefaultPasswordIterations;

    /// <summary>Длина соли в байтах для новых хешей.</summary>
    public int PasswordSaltLength { get; init; } = DefaultPasswordSaltLength;

    /// <summary>Длина ключа в байтах для новых хешей.</summary>
    public int PasswordKeyLength { get; init; } = DefaultPasswordKeyLength;

    /// <summary>
    /// Проверяет настройки. Вызывается фабрикой модуля и адаптерами, которым нужны параметры.
    /// </summary>
    /// <exception cref="ArgumentException">Какое-то значение вне допустимых границ.</exception>
    public void EnsureValid()
    {
        if (SessionLifetime <= TimeSpan.Zero)
        {
            throw new ArgumentException("Срок сессии должен быть положительным.", nameof(SessionLifetime));
        }

        if (ActivityUpdateInterval < TimeSpan.Zero)
        {
            throw new ArgumentException("Интервал обновления активности не может быть отрицательным.", nameof(ActivityUpdateInterval));
        }

        if (PasswordIterations is < MinPasswordIterations or > MaxPasswordIterations)
        {
            throw new ArgumentException(
                $"Число итераций должно быть от {MinPasswordIterations} до {MaxPasswordIterations}.",
                nameof(PasswordIterations));
        }

        if (PasswordSaltLength < MinPasswordSaltLength || PasswordSaltLength > 1024)
        {
            throw new ArgumentException($"Длина соли должна быть от {MinPasswordSaltLength} до 1024 байт.", nameof(PasswordSaltLength));
        }

        if (PasswordKeyLength < MinPasswordKeyLength || PasswordKeyLength > 1024)
        {
            throw new ArgumentException($"Длина ключа должна быть от {MinPasswordKeyLength} до 1024 байт.", nameof(PasswordKeyLength));
        }
    }
}
