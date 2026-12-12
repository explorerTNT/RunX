namespace RunX.Protocol.Domain;

/// <summary>
/// Причина закрытия соединения.
/// </summary>
public enum NexCloseReason
{
    /// <summary>Транспорт закрылся или ошибся, и соединение никто не просил закрывать.</summary>
    TransportClosed = 0,

    /// <summary>Клиент прислал пакет DISCONNECT.</summary>
    ClientDisconnected = 1,

    /// <summary>Рукопожатие не завершилось вовремя.</summary>
    HandshakeTimeout = 2,

    /// <summary>От клиента давно нет пакетов.</summary>
    IdleTimeout = 3,

    /// <summary>Подтверждение не получено после всех повторных отправок.</summary>
    RetransmissionsExhausted = 4,

    /// <summary>Клиент не подтверждает данные, и очередь отправки переполнилась.</summary>
    SendWindowExhausted = 5,

    /// <summary>Клиент нарушил протокол, например превысил предел собираемого сообщения.</summary>
    ProtocolViolation = 6,

    /// <summary>Принудительное отключение.</summary>
    Kicked = 7,

    /// <summary>Остановка сервера или транспорта.</summary>
    Shutdown = 8,
}
