namespace RunX.Protocol.Domain;

/// <summary>
/// Настройки сервера игровых сессий: таймауты, ретрансмиссия и пределы, которые не дают
/// структурам расти по данным клиента. Экземпляр неизменяемый, значения задаются при создании.
/// </summary>
public sealed class NexServerOptions
{
    /// <summary>Интервал прохода обслуживания: таймауты, ретрансмиссия и серверный PING. Больше нуля.</summary>
    public TimeSpan MaintenanceInterval { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Предельное время от создания соединения до завершения рукопожатия (CONNECT).
    /// Не завершившее вовремя соединение закрывается. Ноль снимает предел.
    /// </summary>
    public TimeSpan HandshakeTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Время без входящих пакетов, после которого соединение закрывается. Живой клиент
    /// отвечает на серверный PING, поэтому значение должно быть больше <see cref="PingInterval"/>.
    /// Ноль отключает очистку.
    /// </summary>
    public TimeSpan IdleTimeout { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Интервал серверного PING для установленного соединения. Ноль отключает PING.</summary>
    public TimeSpan PingInterval { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Интервал ожидания подтверждения до повторной отправки пакета. Больше нуля.</summary>
    public TimeSpan RetransmitInterval { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Число повторных отправок одного пакета. Когда подтверждение не получено и после них,
    /// соединение закрывается. Не меньше единицы.
    /// </summary>
    public int MaxRetransmissions { get; init; } = 5;

    /// <summary>
    /// Предел неподтверждённых исходящих пакетов одного соединения. При переполнении соединение
    /// закрывается: клиент не подтверждает данные. Не меньше единицы.
    /// </summary>
    public int MaxPendingPackets { get; init; } = 256;

    /// <summary>
    /// Предел размера входящего сообщения, собираемого из фрагментов. При превышении соединение
    /// закрывается. Больше нуля.
    /// </summary>
    public int MaxIncomingMessageSize { get; init; } = 1024 * 1024;

    /// <summary>
    /// Пауза между фрагментами большого исходящего сообщения. Отправка всех фрагментов подряд
    /// переполняет небольшое окно приёма клиента, и сообщение у него не собирается.
    /// Ноль отключает паузу.
    /// </summary>
    public TimeSpan FragmentPacing { get; init; } = TimeSpan.FromMilliseconds(15);

    /// <summary>Предел числа соединений, включая не завершившие рукопожатие. Не меньше единицы.</summary>
    public int MaxConnections { get; init; } = 1024;

    // Проверяет значения, на которых таймеры и очереди теряют смысл.
    internal void EnsureValid()
    {
        if (MaintenanceInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(MaintenanceInterval), "Интервал обслуживания должен быть больше нуля.");
        }

        if (HandshakeTimeout < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(HandshakeTimeout), "Таймаут рукопожатия не может быть отрицательным.");
        }

        if (IdleTimeout < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(IdleTimeout), "Таймаут простоя не может быть отрицательным.");
        }

        if (PingInterval < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(PingInterval), "Интервал PING не может быть отрицательным.");
        }

        if (FragmentPacing < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(FragmentPacing), "Пауза между фрагментами не может быть отрицательной.");
        }

        if (RetransmitInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(RetransmitInterval), "Интервал ретрансмиссии должен быть больше нуля.");
        }

        if (MaxRetransmissions < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxRetransmissions), "Число повторных отправок должно быть не меньше единицы.");
        }

        if (MaxPendingPackets < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxPendingPackets), "Предел неподтверждённых пакетов должен быть не меньше единицы.");
        }

        if (MaxIncomingMessageSize < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxIncomingMessageSize), "Предел размера сообщения должен быть больше нуля.");
        }

        if (MaxConnections < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxConnections), "Предел числа соединений должен быть не меньше единицы.");
        }
    }
}
