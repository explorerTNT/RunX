namespace RunX.Admin.Domain;

/// <summary>
/// Сессия или билет, выданные аккаунту. Значения токенов в панель не попадают: администратор
/// видит только идентификатор, владельца, время выдачи и признак отзыва.
/// </summary>
/// <param name="Id">Идентификатор сессии или билета.</param>
/// <param name="OwnerAccountId">Аккаунт RunX, которому выдано разрешение.</param>
/// <param name="Kind">Сессия или билет.</param>
/// <param name="IssuedAt">Время выдачи (UTC).</param>
/// <param name="RevokedAt">Время отзыва или null, пока разрешение действует.</param>
public sealed record Session(
    Guid Id,
    Guid OwnerAccountId,
    SessionKind Kind,
    DateTimeOffset IssuedAt,
    DateTimeOffset? RevokedAt)
{
    /// <summary>Разрешение отозвано.</summary>
    public bool IsRevoked => RevokedAt is not null;

    /// <summary>Копия с отметкой об отзыве.</summary>
    public Session WithRevoked(DateTimeOffset revokedAt) => this with { RevokedAt = revokedAt };
}
