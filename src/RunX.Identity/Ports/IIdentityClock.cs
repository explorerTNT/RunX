namespace RunX.Identity.Ports;

/// <summary>Порт времени. В тестах заменяется, чтобы проверять сроки сессий и вызовов.</summary>
public interface IIdentityClock
{
    /// <summary>Текущее время в UTC.</summary>
    DateTimeOffset UtcNow { get; }
}
