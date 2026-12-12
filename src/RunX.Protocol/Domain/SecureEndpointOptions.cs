namespace RunX.Protocol.Domain;

/// <summary>
/// Настройки защищённой точки: учётная запись, которой расшифровываются билеты, и срок
/// их действия. Экземпляр неизменяемый, значения задаются при создании, значений по умолчанию нет.
/// </summary>
public sealed class SecureEndpointOptions
{
    /// <summary>Учётная запись защищённой точки. Обязательна.</summary>
    public required SecureAccount Account { get; init; }

    /// <summary>
    /// Срок действия билета от метки времени выпуска. Билет с более старой меткой отклоняется.
    /// Больше нуля.
    /// </summary>
    public TimeSpan TicketLifetime { get; init; }

    // Проверяет значения, при которых проверка билета теряет смысл.
    internal void EnsureValid()
    {
        ArgumentNullException.ThrowIfNull(Account);

        if (TicketLifetime <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(TicketLifetime), "Срок действия билета должен быть больше нуля.");
        }
    }
}
