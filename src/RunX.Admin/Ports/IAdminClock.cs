namespace RunX.Admin.Ports;

/// <summary>
/// Порт времени: календарное время UTC. Ядро не обращается к системным часам напрямую,
/// поэтому метки аудита предсказуемы в тестах.
/// </summary>
public interface IAdminClock
{
    /// <summary>Текущее календарное время UTC.</summary>
    DateTimeOffset UtcNow { get; }
}
