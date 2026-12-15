namespace RunX.Devices.Domain;

/// <summary>
/// Настройки Devices: лимит устройств на аккаунт и срок вызова. Экземпляр неизменяемый,
/// значения задаются при создании. Значения по документу (8 устройств и 2 минуты) одновременно
/// служат верхними границами: настройка может только ужесточить правила, но не ослабить.
/// </summary>
public sealed class DevicesOptions
{
    /// <summary>Лимит устройств на аккаунт по умолчанию: 8.</summary>
    public const int DefaultMaxDevicesPerAccount = 8;

    /// <summary>Наименьший допустимый лимит устройств: нулевой лишил бы аккаунт возможности привязать хоть одно устройство.</summary>
    public const int MinMaxDevicesPerAccount = 1;

    /// <summary>Наибольший допустимый лимит устройств: значение из проектного документа.</summary>
    public const int MaxDevicesPerAccountLimit = 8;

    /// <summary>Срок вызова по умолчанию: 2 минуты.</summary>
    public static readonly TimeSpan DefaultChallengeLifetime = TimeSpan.FromMinutes(2);

    /// <summary>Наименьший допустимый срок вызова: защита от настройки, при которой устройство не успевает подписать.</summary>
    public static readonly TimeSpan MinChallengeLifetime = TimeSpan.FromSeconds(1);

    /// <summary>Наибольший допустимый срок вызова: значение из проектного документа, защита от длинного окна повтора.</summary>
    public static readonly TimeSpan MaxChallengeLifetime = TimeSpan.FromMinutes(2);

    /// <summary>Сколько устройств аккаунт может привязать одновременно. Отозванные устройства не считаются.</summary>
    public int MaxDevicesPerAccount { get; init; } = DefaultMaxDevicesPerAccount;

    /// <summary>Срок действия вызова с момента выдачи.</summary>
    public TimeSpan ChallengeLifetime { get; init; } = DefaultChallengeLifetime;

    /// <summary>
    /// Проверяет настройки. Вызывается фабрикой модуля.
    /// </summary>
    /// <exception cref="ArgumentException">Какое-то значение вне допустимых границ.</exception>
    public void EnsureValid()
    {
        if (MaxDevicesPerAccount is < MinMaxDevicesPerAccount or > MaxDevicesPerAccountLimit)
        {
            throw new ArgumentException(
                $"Лимит устройств должен быть от {MinMaxDevicesPerAccount} до {MaxDevicesPerAccountLimit}.",
                nameof(MaxDevicesPerAccount));
        }

        if (ChallengeLifetime < MinChallengeLifetime || ChallengeLifetime > MaxChallengeLifetime)
        {
            throw new ArgumentException(
                $"Срок вызова должен быть от {MinChallengeLifetime.TotalSeconds} до {MaxChallengeLifetime.TotalSeconds} секунд.",
                nameof(ChallengeLifetime));
        }
    }
}
