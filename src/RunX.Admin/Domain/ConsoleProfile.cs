namespace RunX.Admin.Domain;

/// <summary>
/// Профиль консоли: пользователь сервера аккаунтов для консоли (BaaS) с его привязкой к аккаунту RunX.
/// Показываются только внутренний идентификатор RunX, ник и времена. Внешние идентификаторы профиля,
/// аккаунты устройства из запросов консоли и её поля в запись не попадают, поэтому не могут оказаться
/// на странице или в журнале.
/// </summary>
/// <param name="AccountId">Аккаунт RunX или null, пока профиль не привязан.</param>
/// <param name="Nickname">Ник аккаунта RunX или null, если аккаунт неизвестен или профиля нет.</param>
/// <param name="CreatedAt">Время создания профиля (UTC).</param>
/// <param name="LastSeenAt">Время последнего успешного входа или запроса консоли (UTC) или null, если отметки нет.</param>
public sealed record ConsoleProfile(Guid? AccountId, string? Nickname, DateTimeOffset CreatedAt, DateTimeOffset? LastSeenAt)
{
    /// <summary>Профиль привязан к аккаунту RunX.</summary>
    public bool IsLinked => AccountId is not null;

    /// <summary>Время последнего обращения или время создания, если обращений ещё не было.</summary>
    public DateTimeOffset ActivityAt => LastSeenAt ?? CreatedAt;
}
