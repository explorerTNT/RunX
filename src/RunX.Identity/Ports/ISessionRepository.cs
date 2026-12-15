using RunX.Identity.Domain;

namespace RunX.Identity.Ports;

/// <summary>
/// Порт хранилища сессий. Отзыв идёт отдельными командами, а не общей записью строки:
/// обновление времени активности никогда не отменяет отзыв, сделанный конкурентно.
/// </summary>
public interface ISessionRepository
{
    /// <summary>Добавляет сессию. Идентификатор и хеш токена уникальны в хранилище.</summary>
    Task AddAsync(Session session, CancellationToken cancellationToken);

    /// <summary>Находит сессию по идентификатору или возвращает null.</summary>
    Task<Session?> FindByIdAsync(ulong sessionId, CancellationToken cancellationToken);

    /// <summary>Находит сессию по хешу токена или возвращает null.</summary>
    Task<Session?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>
    /// Обновляет время последней активности сессии. Не меняет срок действия и не отменяет отзыв.
    /// </summary>
    Task UpdateActivityAsync(ulong sessionId, DateTimeOffset lastActivityAt, CancellationToken cancellationToken);

    /// <summary>
    /// Отзывает сессию, если она существует и ещё не отозвана. Возвращает true, если отзыв
    /// выполнен этим вызовом; false, если сессии нет или она отозвана ранее.
    /// </summary>
    Task<bool> RevokeAsync(ulong sessionId, DateTimeOffset revokedAt, CancellationToken cancellationToken);

    /// <summary>Отзывает все действующие сессии аккаунта и возвращает их число.</summary>
    Task<int> RevokeAllAsync(AccountId accountId, DateTimeOffset revokedAt, CancellationToken cancellationToken);

    /// <summary>
    /// Отзывает все действующие сессии аккаунта, кроме <paramref name="keptSessionId"/>.
    /// Возвращает число отозванных сессий.
    /// </summary>
    Task<int> RevokeAllExceptAsync(AccountId accountId, ulong keptSessionId, DateTimeOffset revokedAt, CancellationToken cancellationToken);

    /// <summary>Удаляет сессии, срок которых истёк к моменту <paramref name="now"/>, и возвращает их число.</summary>
    Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
