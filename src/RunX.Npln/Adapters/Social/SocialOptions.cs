namespace RunX.Npln.Adapters;

/// <summary>
/// Настройки социальных служб NPLN, раздел Npln:Social. Значения по умолчанию: контракт настоящей службы,
/// который игра измеряет на консоли.
/// </summary>
public sealed class SocialOptions
{
    public const string SectionName = "Npln:Social";

    /// <summary>Интервал пинга, который PresenceService объявляет в сердечном сигнале: клиент пингует по нему.</summary>
    public TimeSpan PresenceHeartbeatInterval { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Срок, после которого клиент сдаётся, если нет ответа на свой пинг.</summary>
    public TimeSpan PresenceDeadline { get; set; } = TimeSpan.FromSeconds(50);

    /// <summary>Сердечный сигнал KeepAlive без повода: заметно меньше объявленного срока.</summary>
    public TimeSpan PresenceBeat { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Перепроверка присутствия друзей без события: страховка на случай изменения списка друзей.</summary>
    public TimeSpan PresencePollInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Интервал удержания, который Friends объявляет в первом сообщении потока.</summary>
    public TimeSpan FriendKeepAliveInterval { get; set; } = TimeSpan.FromSeconds(50);

    /// <summary>Сигнал удержания потока друзей: с запасом внутри объявленного интервала.</summary>
    public TimeSpan FriendBeat { get; set; } = TimeSpan.FromSeconds(25);

    /// <summary>Перепроверка списка друзей: изменение уходит сразу, не дожидаясь принудительного снимка.</summary>
    public TimeSpan FriendChangePollInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Принудительный полный снимок списка друзей.</summary>
    public TimeSpan FriendSnapshotInterval { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Бюджет байт на одно сообщение потока друзей. Весь список одним сообщением обрывает разборщик игры.</summary>
    public int FriendMessageBudgetBytes { get; set; } = 4096;

    /// <summary>Период сигналов удержания потока лобби.</summary>
    public TimeSpan LobbyHeartbeat { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>Простой, который поток лобби объявляет клиенту: три пропущенных сигнала.</summary>
    public TimeSpan LobbyIdleTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Очередь сообщений одного слушателя лобби. Заполненная очередь теряет сообщение для этого слушателя.</summary>
    public int LobbyQueueCapacity { get; set; } = 64;

    /// <summary>Простой, который Messaging объявляет в первом сигнале потока.</summary>
    public TimeSpan MessageIdleTimeout { get; set; } = TimeSpan.FromSeconds(95);

    /// <summary>Период сигналов удержания потока сообщений.</summary>
    public TimeSpan MessageBeat { get; set; } = TimeSpan.FromSeconds(45);

    /// <summary>Предел размера тела одного сообщения, байт.</summary>
    public int MessageMaxBodyBytes { get; set; } = 16 * 1024;

    /// <summary>Предел получателей одного сообщения.</summary>
    public int MessageMaxReceivers { get; set; } = 16;

    /// <summary>Предел недоставленных сообщений и подтверждений в очереди игрока.</summary>
    public int MessageMaxQueued { get; set; } = 100;

    /// <summary>Срок жизни недоставленного сообщения.</summary>
    public TimeSpan MessageMaxAge { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Период сигналов удержания подписки на расписание обслуживания.</summary>
    public TimeSpan MaintenanceHeartbeat { get; set; } = TimeSpan.FromSeconds(20);
}
