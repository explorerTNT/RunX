namespace RunX.Identity.Domain;

/// <summary>
/// Сессия аккаунта: идентификатор, аккаунт, вид, время создания, срок, время отзыва и время
/// последней активности. Токен доступа в сессии не хранится, только его хеш.
/// </summary>
public sealed record Session
{
    /// <summary>Создаёт сессию.</summary>
    public Session(
        ulong id,
        AccountId accountId,
        SessionKind kind,
        string tokenHash,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt,
        DateTimeOffset? revokedAt,
        DateTimeOffset lastActivityAt)
    {
        if (id == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(id), "Идентификатор сессии не задан.");
        }

        if (accountId.IsNone)
        {
            throw new ArgumentException("Аккаунт сессии не задан.", nameof(accountId));
        }

        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        ArgumentNullException.ThrowIfNull(tokenHash);
        if (tokenHash.Length == 0)
        {
            throw new ArgumentException("Хеш токена не задан.", nameof(tokenHash));
        }

        if (expiresAt <= createdAt)
        {
            throw new ArgumentException("Срок действия сессии должен быть позже времени создания.", nameof(expiresAt));
        }

        if (revokedAt is not null && revokedAt < createdAt)
        {
            throw new ArgumentException("Время отзыва не может быть раньше времени создания.", nameof(revokedAt));
        }

        if (lastActivityAt < createdAt)
        {
            throw new ArgumentException("Время активности не может быть раньше времени создания.", nameof(lastActivityAt));
        }

        Id = id;
        AccountId = accountId;
        Kind = kind;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
        RevokedAt = revokedAt;
        LastActivityAt = lastActivityAt;
    }

    /// <summary>Идентификатор сессии. Случайный, выдаётся генератором.</summary>
    public ulong Id { get; }

    /// <summary>Аккаунт, которому выдана сессия.</summary>
    public AccountId AccountId { get; }

    /// <summary>Вид сессии: чем подтвердил себя клиент при входе.</summary>
    public SessionKind Kind { get; }

    /// <summary>Хеш токена доступа (SHA-256). Сам токен не хранится.</summary>
    public string TokenHash { get; }

    /// <summary>Время создания в UTC.</summary>
    public DateTimeOffset CreatedAt { get; }

    /// <summary>Срок действия в UTC. Сессия недействительна начиная с этого момента.</summary>
    public DateTimeOffset ExpiresAt { get; }

    /// <summary>Время отзыва в UTC или null, если сессия не отозвана.</summary>
    public DateTimeOffset? RevokedAt { get; }

    /// <summary>Время последней активности в UTC.</summary>
    public DateTimeOffset LastActivityAt { get; }

    /// <summary>Сессия отозвана.</summary>
    public bool IsRevoked => RevokedAt is not null;

    /// <summary>Срок действия истёк к моменту <paramref name="now"/>.</summary>
    public bool IsExpiredAt(DateTimeOffset now) => now >= ExpiresAt;

    /// <summary>Сессия не отозвана и не истекла к моменту <paramref name="now"/>.</summary>
    public bool IsValidAt(DateTimeOffset now) => !IsRevoked && !IsExpiredAt(now);

    /// <summary>Возвращает сессию, отозванную в момент <paramref name="revokedAt"/>. Повторный отзыв ничего не меняет.</summary>
    public Session Revoke(DateTimeOffset revokedAt) =>
        IsRevoked ? this : new Session(Id, AccountId, Kind, TokenHash, CreatedAt, ExpiresAt, revokedAt, LastActivityAt);

    /// <summary>Возвращает сессию с обновлённым временем активности. Время не движется назад.</summary>
    public Session Touch(DateTimeOffset lastActivityAt) =>
        lastActivityAt <= LastActivityAt
            ? this
            : new Session(Id, AccountId, Kind, TokenHash, CreatedAt, ExpiresAt, RevokedAt, lastActivityAt);

    /// <summary>Не выводит хеш токена.</summary>
    public override string ToString() =>
        $"Session {{ Id = {Id}, AccountId = {AccountId}, Kind = {Kind}, CreatedAt = {CreatedAt:O}, " +
        $"ExpiresAt = {ExpiresAt:O}, RevokedAt = {RevokedAt:O}, LastActivityAt = {LastActivityAt:O} }}";
}
