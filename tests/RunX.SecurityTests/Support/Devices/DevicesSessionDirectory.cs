using RunX.Devices.Ports;
using RunX.Identity.Domain;

namespace RunX.SecurityTests.Support.Devices;

/// <summary>
/// Каталог сессий Identity в памяти: читает тестовое хранилище Identity по правилам
/// документа (сессия не отозвана, не истекла, аккаунт активен).
/// </summary>
internal sealed class DevicesSessionDirectory : IDeviceSessionDirectory
{
    private readonly IdentityMemoryStore _store;
    private readonly IdentityManualClock _clock;

    /// <summary>Создаёт каталог поверх хранилища Identity и управляемых часов.</summary>
    public DevicesSessionDirectory(IdentityMemoryStore store, IdentityManualClock clock)
    {
        _store = store;
        _clock = clock;
    }

    /// <inheritdoc />
    public async ValueTask<SessionDirectoryEntry?> FindActiveAsync(AccountId accountId, ulong sessionId, CancellationToken cancellationToken)
    {
        if (sessionId == 0)
        {
            return null;
        }

        var session = await _store.FindByIdAsync(sessionId, cancellationToken);
        if (session is null || session.AccountId != accountId || !session.IsValidAt(_clock.UtcNow))
        {
            return null;
        }

        var account = await _store.FindByIdAsync(accountId, cancellationToken);
        return account is { Status: AccountStatus.Active }
            ? new SessionDirectoryEntry(session.Id, session.AccountId, session.Kind)
            : null;
    }
}
