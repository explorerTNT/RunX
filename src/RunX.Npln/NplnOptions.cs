namespace RunX.Npln;

/// <summary>Настройки сервера NPLN, раздел Npln.</summary>
public sealed class NplnOptions
{
    public const string SectionName = "Npln";

    /// <summary>Срок токена доступа, как у настоящего сервера: 8 часов.</summary>
    public TimeSpan TokenLifetime { get; set; } = TimeSpan.FromHours(8);

    /// <summary>Внутренний порт сервера NPLN: обратный прокси направляет сюда вызовы тенанта по HTTP/2 без TLS.</summary>
    public int Port { get; set; } = 5081;

    /// <summary>Внутренний порт службы сессий (gamesync): игра подключается к нему отдельным соединением.</summary>
    public int SessionPort { get; set; } = 5082;

    /// <summary>Публичное имя сервера RunX: его игра получает адресом службы сессий.</summary>
    public string PublicHost { get; set; } = string.Empty;

    /// <summary>Публичный порт службы сессий, который открывает обратный прокси.</summary>
    public int PublicSessionPort { get; set; } = 7575;

    /// <summary>Открывает частные битвы игроку с новым сохранением без сыгранной открытой битвы.</summary>
    public bool UnlockPrivateBattle { get; set; } = true;

    /// <summary>Начальный уровень игрока для нового сохранения, от 1 до 10. С 4 открываются salmon run, магазины и шкафчики.</summary>
    public int StarterLevel { get; set; } = 4;

    /// <summary>
    /// Игроку без друзей возвращается единственная запись друга, он сам. Пустой список друзей измеренно
    /// роняет разборщик площадки игры. Допущение до проверки на консоли, описано в SelfFriendDirectory.
    /// </summary>
    public bool SelfFriendWhenAlone { get; set; } = true;
}
