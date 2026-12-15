using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.Identity.Adapters;

/// <summary>
/// Проверка сессий для других модулей поверх хранилища Identity. Действующей считается сессия,
/// которая не отозвана и не истекла по часам модуля; всё остальное выглядит как отсутствующее.
/// </summary>
public sealed class SessionDirectory : ISessionDirectory
{
    private readonly ISessionRepository _sessions;
    private readonly IIdentityClock _clock;

    /// <summary>Создает каталог сессий поверх хранилища и часов модуля.</summary>
    public SessionDirectory(ISessionRepository sessions, IIdentityClock clock)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(clock);
        _sessions = sessions;
        _clock = clock;
    }

    /// <inheritdoc />
    public async ValueTask<ActiveSessionEntry?> FindActiveAsync(AccountId accountId, ulong sessionId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Нулевой идентификатор сессии или аккаунта не ищется: таких записей в хранилище нет.
        if (accountId.IsNone || sessionId == 0)
        {
            return null;
        }
        var session = await _sessions.FindByIdAsync(sessionId, cancellationToken);
        if (session is null || session.AccountId != accountId || !session.IsValidAt(_clock.UtcNow))
        {
            return null;
        }
        return new ActiveSessionEntry(session.AccountId, session.Id, session.Kind, session.ExpiresAt);
    }
}
