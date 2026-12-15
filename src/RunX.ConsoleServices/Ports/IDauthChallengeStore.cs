using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Ports;

/// <summary>
/// Порт хранилища вызовов dauth. Вызов ищется по закодированному значению, которое консоль
/// получила в ответ на запрос вызова и присылает обратно в запросе токена. Вызовы действуют
/// одну минуту; просроченные хранилище не возвращает и удаляет.
/// </summary>
public interface IDauthChallengeStore
{
    /// <summary>Сохраняет вызов.</summary>
    Task SaveAsync(DauthChallenge challenge, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает вызов по закодированному значению или null, если вызова нет или его срок истёк.
    /// </summary>
    Task<DauthChallenge?> FindAsync(string encodedChallenge, CancellationToken cancellationToken);
}
