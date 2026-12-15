using RunX.Devices.Ports;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.UnitTests.Support.Devices;

/// <summary>
/// Каталог аккаунтов, который считает любой аккаунт активным: проверяет путь входа,
/// где отказ приходит только от выдачи сессий.
/// </summary>
internal sealed class StubAccountDirectory : IAccountDirectory
{
    /// <inheritdoc />
    public ValueTask<AccountDirectoryEntry?> FindActiveAsync(AccountId accountId, CancellationToken cancellationToken) =>
        new(new AccountDirectoryEntry(accountId, "stub"));
}
