namespace RunX.Protocol.Ports;

/// <summary>
/// Порт времени: монотонные часы и отложенное ожидание. Ядро не обращается к системным часам,
/// поэтому таймауты и ретрансмиссия считаются на управляемом времени.
/// </summary>
public interface IProtocolClock
{
    /// <summary>Текущее монотонное время. Точка отсчёта не определена, значение только растёт.</summary>
    TimeSpan Now { get; }

    /// <summary>Возвращает задачу, которая завершится через <paramref name="delay"/> или при отмене.</summary>
    Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken);
}
