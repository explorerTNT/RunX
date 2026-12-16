using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.Identity.Adapters.Memory;

/// <summary>
/// Хеши паролей в памяти процесса. Временная реализация на время, пока в RunX.Infrastructure
/// нет хранилища на PostgreSQL. Хранятся только хеши, сами пароли сюда не попадают.
/// Потокобезопасно.
/// </summary>
public sealed class InMemoryPasswordRepository : IPasswordRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<ulong, PasswordCredential> _credentials = [];

    /// <inheritdoc />
    public Task<PasswordCredential?> FindByAccountIdAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_credentials.TryGetValue(accountId.Value, out var credential) ? credential : null);
        }
    }

    /// <inheritdoc />
    public Task SaveAsync(PasswordCredential credential, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(credential);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _credentials[credential.AccountId.Value] = credential;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _credentials.Remove(accountId.Value);
        }

        return Task.CompletedTask;
    }
}
