using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.UnitTests.Support.ConsoleServices;

/// <summary>
/// Каталог аккаунтов для проверок привязки: знает ники аккаунтов, созданных напрямую
/// в тесте, и умеет делать аккаунт недоступным (отключённым или удалённым).
/// </summary>
internal sealed class ControllableAccountDirectory : IAccountDirectory
{
    private readonly Dictionary<ulong, string> _nicknames = [];
    private readonly HashSet<ulong> _unavailable = [];

    /// <summary>Добавляет активный аккаунт с ником.</summary>
    public void Add(AccountId accountId, string nickname) => _nicknames[accountId.Value] = nickname;

    /// <summary>Помечает аккаунт отключённым или удалённым.</summary>
    public void MakeUnavailable(AccountId accountId) => _unavailable.Add(accountId.Value);

    /// <inheritdoc />
    public ValueTask<AccountDirectoryEntry?> FindActiveAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return new ValueTask<AccountDirectoryEntry?>(
            !_unavailable.Contains(accountId.Value) && _nicknames.TryGetValue(accountId.Value, out var nickname)
                ? new AccountDirectoryEntry(accountId, nickname)
                : null);
    }
}
