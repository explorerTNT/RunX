using RunX.Devices.Domain;

namespace RunX.Devices.Ports;

/// <summary>
/// Порт хранилища вызовов. Взять и погасить разделены на чтение и атомарное погашение:
/// погашение возвращает false, если вызов уже погашен конкурентно, поэтому одна попытка
/// входа расходует вызов ровно один раз. Погашенный вызов остаётся в хранилище до удаления
/// истёкших, чтобы повторную попытку можно было отличить от неизвестного вызова.
/// </summary>
public interface IDeviceChallengeStore
{
    /// <summary>Сохраняет вызов. Идентификатор вызова уникален в хранилище.</summary>
    Task SaveAsync(DeviceChallenge challenge, CancellationToken cancellationToken);

    /// <summary>Возвращает вызов в любом состоянии (в том числе погашенный) или null, если он не найден.</summary>
    Task<DeviceChallenge?> FindAsync(ulong challengeId, CancellationToken cancellationToken);

    /// <summary>
    /// Погашает вызов, если он существует и ещё не погашен. Возвращает true, если вызов погашен
    /// этим вызовом; false, если вызова нет или он погашен ранее.
    /// </summary>
    Task<bool> TryConsumeAsync(ulong challengeId, DateTimeOffset consumedAt, CancellationToken cancellationToken);

    /// <summary>Удаляет вызовы, срок которых истёк к моменту <paramref name="now"/>, и возвращает их число.</summary>
    Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
