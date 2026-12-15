namespace RunX.Admin.Domain;

/// <summary>
/// Зарегистрированное устройство: собственный случайный Device ID и владелец. Публичный ключ
/// устройства и его идентификаторы в панель не попадают, приватный ключ серверу не передаётся.
/// </summary>
/// <param name="Id">Собственный случайный идентификатор устройства.</param>
/// <param name="OwnerAccountId">Аккаунт RunX, к которому привязано устройство.</param>
/// <param name="CreatedAt">Время регистрации (UTC).</param>
/// <param name="RevokedAt">Время отзыва или null, пока устройство активно.</param>
public sealed record Device(Guid Id, Guid OwnerAccountId, DateTimeOffset CreatedAt, DateTimeOffset? RevokedAt)
{
    /// <summary>Устройство отозвано.</summary>
    public bool IsRevoked => RevokedAt is not null;

    /// <summary>Копия с отметкой об отзыве.</summary>
    public Device WithRevoked(DateTimeOffset revokedAt) => this with { RevokedAt = revokedAt };
}
