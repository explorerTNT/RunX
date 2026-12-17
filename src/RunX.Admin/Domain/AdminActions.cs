namespace RunX.Admin.Domain;

/// <summary>
/// Каталог действий администратора для аудита. Технические имена записываются в журнал,
/// русские подписи показываются в интерфейсе и в фильтре.
/// </summary>
public static class AdminActions
{
    /// <summary>Успешный вход администратора.</summary>
    public const string Login = "admin.login";

    /// <summary>Блокировка аккаунта.</summary>
    public const string BlockAccount = "account.block";

    /// <summary>Разблокировка аккаунта.</summary>
    public const string UnblockAccount = "account.unblock";

    /// <summary>Смена роли аккаунта.</summary>
    public const string ChangeAccountRole = "account.role";

    /// <summary>Отзыв устройства.</summary>
    public const string RevokeDevice = "device.revoke";

    /// <summary>Отзыв сессии.</summary>
    public const string RevokeSession = "session.revoke";

    /// <summary>Отзыв билета.</summary>
    public const string RevokeTicket = "ticket.revoke";

    /// <summary>Закрытие комнаты.</summary>
    public const string CloseRoom = "room.close";

    /// <summary>Выдача кода привязки консоли.</summary>
    public const string IssueConsoleLinkCode = "console.link-code";

    /// <summary>Известные действия с русскими подписями в порядке добавления.</summary>
    public static readonly IReadOnlyList<KeyValuePair<string, string>> Known =
    [
        new(Login, "Вход администратора"),
        new(BlockAccount, "Блокировка аккаунта"),
        new(UnblockAccount, "Разблокировка аккаунта"),
        new(ChangeAccountRole, "Смена роли аккаунта"),
        new(RevokeDevice, "Отзыв устройства"),
        new(RevokeSession, "Отзыв сессии"),
        new(RevokeTicket, "Отзыв билета"),
        new(CloseRoom, "Закрытие комнаты"),
        new(IssueConsoleLinkCode, "Выдача кода привязки консоли"),
    ];

    /// <summary>Русская подпись действия или техническое имя, если действие неизвестно.</summary>
    public static string Describe(string action)
    {
        ArgumentNullException.ThrowIfNull(action);

        foreach (var known in Known)
        {
            if (string.Equals(known.Key, action, StringComparison.Ordinal))
            {
                return known.Value;
            }
        }

        return action;
    }

    /// <summary>Есть ли действие в каталоге.</summary>
    public static bool IsKnown(string action) =>
        Known.Any(known => string.Equals(known.Key, action, StringComparison.Ordinal));

    /// <summary>Русская подпись типа объекта или техническое имя, если тип неизвестен.</summary>
    public static string DescribeTarget(string targetType) =>
        targetType switch
        {
            AuditTarget.Admin => "администратор",
            AuditTarget.Account => "аккаунт",
            AuditTarget.Device => "устройство",
            AuditTarget.Session => "сессия",
            AuditTarget.Ticket => "билет",
            AuditTarget.Room => "комната",
            AuditTarget.Console => "консоль",
            _ => targetType,
        };
}
