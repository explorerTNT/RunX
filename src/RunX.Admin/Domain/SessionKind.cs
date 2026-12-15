namespace RunX.Admin.Domain;

/// <summary>Вид выданного аккаунту разрешения: сессия или билет.</summary>
public enum SessionKind
{
    /// <summary>Активная сессия аккаунта.</summary>
    Session = 0,

    /// <summary>Билет, выданный аккаунту для подключения к игровой точке.</summary>
    Ticket = 1,
}
