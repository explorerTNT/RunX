using RunX.Identity.Domain;

namespace RunX.Identity.Ports;

/// <summary>
/// Порт проверки сессий для других модулей. Отвечает, действует ли сессия аккаунта в настоящий момент.
/// </summary>
public interface ISessionDirectory
{
    /// <summary>
    /// Находит действующую сессию аккаунта: не отозвана и не истекла. Для неизвестной, чужой,
    /// отозванной и истёкшей сессии возвращает null, чтобы состояние чужих сессий не раскрывалось.
    /// </summary>
    ValueTask<ActiveSessionEntry?> FindActiveAsync(AccountId accountId, ulong sessionId, CancellationToken cancellationToken);
}
