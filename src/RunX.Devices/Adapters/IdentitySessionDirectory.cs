using RunX.Devices.Ports;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.Devices.Adapters;

/// <summary>
/// Проверка сессии при привязке устройства поверх каталога сессий Identity.
/// Переводит снимок сессии Identity в запись каталога устройств, ничего не добавляя.
/// </summary>
public sealed class IdentitySessionDirectory : IDeviceSessionDirectory
{
    private readonly ISessionDirectory _sessions;

    /// <summary>Создает каталог поверх порта Identity.</summary>
    public IdentitySessionDirectory(ISessionDirectory sessions)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        _sessions = sessions;
    }

    /// <inheritdoc />
    public async ValueTask<SessionDirectoryEntry?> FindActiveAsync(AccountId accountId, ulong sessionId, CancellationToken cancellationToken)
    {
        var session = await _sessions.FindActiveAsync(accountId, sessionId, cancellationToken);
        return session is null
            ? null
            : new SessionDirectoryEntry(session.SessionId, session.AccountId, session.Kind);
    }
}
