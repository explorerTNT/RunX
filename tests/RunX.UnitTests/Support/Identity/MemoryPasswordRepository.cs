using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.UnitTests.Support.Identity;

/// <summary>
/// Хранилище учётных данных в памяти: чтение, запись с заменой, удаление.
/// </summary>
internal sealed class MemoryPasswordRepository : IPasswordRepository
{
    private readonly MemoryUnitOfWork? _log;
    private readonly Dictionary<AccountId, PasswordCredential> _credentials = [];

    /// <summary>Создаёт пустое хранилище. <paramref name="log"/> получает записи об операциях.</summary>
    public MemoryPasswordRepository(MemoryUnitOfWork? log = null)
    {
        _log = log;
    }

    /// <inheritdoc />
    public Task<PasswordCredential?> FindByAccountIdAsync(AccountId accountId, CancellationToken cancellationToken) =>
        Task.FromResult(_credentials.GetValueOrDefault(accountId));

    /// <inheritdoc />
    public Task SaveAsync(PasswordCredential credential, CancellationToken cancellationToken)
    {
        _log?.Record("passwords.save");
        _credentials[credential.AccountId] = credential;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        _log?.Record("passwords.delete");
        _credentials.Remove(accountId);
        return Task.CompletedTask;
    }
}
