namespace RunX.Protocol.Ports;

/// <summary>
/// Порт времени: монотонные часы, календарное время и отложенное ожидание. Ядро не обращается
/// к системным часам, поэтому таймауты, ретрансмиссия и сроки действия билетов считаются
/// на управляемом времени.
/// </summary>
public interface IProtocolClock
{
    /// <summary>Текущее монотонное время. Точка отсчёта не определена, значение только растёт.</summary>
    TimeSpan Now { get; }

    /// <summary>Текущее календарное время UTC. Нужен для меток времени и срока действия билетов.</summary>
    DateTimeOffset UtcNow { get; }

    /// <summary>Возвращает задачу, которая завершится через <paramref name="delay"/> или при отмене.</summary>
    Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken);
}
