namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Настройки группы сессий, раздел Npln:Sessions. Адреса, которые игра получает от сервера,
/// берутся отсюда, а по умолчанию из PublicHost и PublicSessionPort общих настроек NPLN.
/// Секреты в журнал не пишутся.
/// </summary>
public sealed class NplnSessionsOptions
{
    public const string SectionName = "Npln:Sessions";

    /// <summary>Адрес, который игра получает списком серверов задержки. Пусто: адрес STUN.</summary>
    public string LatencyHost { get; set; } = string.Empty;

    /// <summary>Порт серверов задержки. 0: порт STUN.</summary>
    public int LatencyPort { get; set; }

    /// <summary>Публичный адрес STUN-сервера. Пусто: PublicHost общих настроек.</summary>
    public string StunHost { get; set; } = string.Empty;

    /// <summary>Порт STUN-сервера и встроенного UDP-отвеччика: 3478, как у coturn.</summary>
    public int StunPort { get; set; } = 3478;

    /// <summary>Адрес, на котором UDP-отвеччик слушает пробы. По умолчанию все адреса.</summary>
    public string StunListenAddress { get; set; } = "0.0.0.0";

    /// <summary>Выключает встроенный отвеччик, когда STUN на этом порту обслуживает внешний coturn.</summary>
    public bool StunResponderEnabled { get; set; } = true;

    /// <summary>Публичный адрес TURN-сервера. Пусто: PublicHost общих настроек, если задан секрет.</summary>
    public string TurnHost { get; set; } = string.Empty;

    public int TurnPort { get; set; } = 3478;

    /// <summary>Секрет coturn (static-auth-secret) для временных учётных данных. Пусто: выдаётся только STUN.</summary>
    public string TurnSecret { get; set; } = string.Empty;

    public TimeSpan TurnCredentialLifetime { get; set; } = TimeSpan.FromHours(1);

    /// <summary>Сколько комната живёт без SyncGameSession хоста.</summary>
    public TimeSpan RoomLifetime { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>Предел ожидания полного пула подбора: после него билет отвечает TIMED_OUT.</summary>
    public TimeSpan MatchmakingWaitLimit { get; set; } = TimeSpan.FromMinutes(10);

    public TimeSpan DelegationLifetime { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Срок кода комнаты.</summary>
    public TimeSpan AliasLifetime { get; set; } = TimeSpan.FromHours(1);

    /// <summary>Пауза между сообщениями потока билета: машина состояний игры должна увидеть переход.</summary>
    public TimeSpan TrackPause { get; set; } = TimeSpan.FromMilliseconds(300);

    /// <summary>Период уборки того, что умерло само.</summary>
    public TimeSpan SweepInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Период повторной отправки документов наблюдателям KeepUserSession.</summary>
    public TimeSpan DocumentRefreshInterval { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>Очередь сигналов одного наблюдателя: не успевший читать получает Unavailable и переподписывается.</summary>
    public int WatchQueueCapacity { get; set; } = 256;

    /// <summary>Вместимость комнаты, у которой нет ни конфигурации подбора, ни явного лимита.</summary>
    public int DefaultRoomCapacity { get; set; } = 8;
}
