using RunX.Devices.Ports;
using RunX.Identity.Domain;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests.Support.Devices;

/// <summary>
/// Каталог сессий Identity в памяти для тестов Devices: читает тестовое хранилище сессий
/// и аккаунтов Identity по правилам документа (сессия не отозвана, не истекла, аккаунт активен).
/// Не потокобезопасно.
/// </summary>
internal sealed class MemoryDeviceSessionDirectory : IDeviceSessionDirectory
{
    private readonly MemorySessionRepository _sessions;
    private readonly MemoryAccountRepository _accounts;
    private readonly ManualIdentityClock _clock;

    /// <summary>Создаёт каталог поверх тестовых хранилищ Identity и управляемых часов.</summary>
    public MemoryDeviceSessionDirectory(MemorySessionRepository sessions, MemoryAccountRepository accounts, ManualIdentityClock clock)
    {
        _sessions = sessions;
        _accounts = accounts;
        _clock = clock;
    }

    /// <summary>Число вызовов поиска: проверяет, что без сессии каталог не опрашивается.</summary>
    public int FindCalls { get; set; }

    /// <inheritdoc />
    public async ValueTask<SessionDirectoryEntry?> FindActiveAsync(AccountId accountId, ulong sessionId, CancellationToken cancellationToken)
    {
        FindCalls++;
        if (sessionId == 0)
        {
            return null;
        }

        var session = await _sessions.FindByIdAsync(sessionId, cancellationToken);
        if (session is null || session.AccountId != accountId || !session.IsValidAt(_clock.UtcNow))
        {
            return null;
        }

        var account = await _accounts.FindByIdAsync(accountId, cancellationToken);
        return account is { Status: AccountStatus.Active }
            ? new SessionDirectoryEntry(session.Id, session.AccountId, session.Kind)
            : null;
    }
}
