namespace RunX.Protocol.Ports;

/// <summary>
/// Уровень записи в логе протокола.
/// </summary>
public enum ProtocolLogLevel
{
    /// <summary>Подробная диагностика отдельного пакета.</summary>
    Debug = 0,

    /// <summary>Событие жизненного цикла соединения.</summary>
    Information = 1,

    /// <summary>Отклонённый пакет или ошибка, после которой соединение продолжает работать.</summary>
    Warning = 2,

    /// <summary>Ошибка обслуживания сервера.</summary>
    Error = 3,
}
