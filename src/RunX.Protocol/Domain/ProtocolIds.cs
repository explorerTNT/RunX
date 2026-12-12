namespace RunX.Protocol.Domain;

/// <summary>
/// Справочник номеров протоколов RMC. Номер протокола есть в каждом сообщении
/// и определяет, к какому набору методов оно относится.
/// </summary>
public static class ProtocolIds
{
    /// <summary>Обход NAT (NATTraversal).</summary>
    public const ushort NatTraversal = 0x03;

    /// <summary>Выдача билетов (TicketGranting).</summary>
    public const ushort TicketGranting = 0x0A;

    /// <summary>Защищённое соединение (SecureConnection).</summary>
    public const ushort SecureConnection = 0x0B;

    /// <summary>Уведомления: отправка только от сервера к клиенту.</summary>
    public const ushort Notifications = 0x0E;

    /// <summary>Matchmaking (MatchMaking).</summary>
    public const ushort MatchMaking = 0x15;

    /// <summary>Расширение MatchMakingExt.</summary>
    public const ushort MatchMakingExt = 0x32;

    /// <summary>Расширение MatchmakeExtension.</summary>
    public const ushort MatchmakeExtension = 0x6D;

    /// <summary>Служебный протокол Utility.</summary>
    public const ushort Utility = 0x6E;

    /// <summary>Рейтинг (Ranking).</summary>
    public const ushort Ranking = 0x70;
}
