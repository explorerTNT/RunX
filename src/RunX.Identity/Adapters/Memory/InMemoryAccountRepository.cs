using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.Identity.Adapters.Memory;

/// <summary>
/// Аккаунты в памяти процесса. Временная реализация на время, пока в RunX.Infrastructure
/// нет хранилища на PostgreSQL: данные живут до остановки процесса. Потокобезопасно.
/// Ник уникален без учёта регистра: индекс по нормализованной форме обновляется вместе
/// с записью аккаунта.
/// </summary>
public sealed class InMemoryAccountRepository : IAccountRepository
{
    private readonly object _gate = new();
    private readonly SortedDictionary<ulong, Account> _accounts = [];
    private readonly Dictionary<string, ulong> _nicknames = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<Account?> FindByIdAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_accounts.TryGetValue(accountId.Value, out var account) ? account : null);
        }
    }

    /// <inheritdoc />
    public Task<Account?> FindByNicknameAsync(string normalizedNickname, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(normalizedNickname);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(
                _nicknames.TryGetValue(normalizedNickname, out var id) && _accounts.TryGetValue(id, out var account) ? account : null);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<Account>> ListAsync(int offset, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<Account>>(_accounts.Values.Skip(offset).Take(limit).ToArray());
        }
    }

    /// <inheritdoc />
    public Task<bool> TryAddAsync(Account account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_accounts.ContainsKey(account.Id.Value) || _nicknames.ContainsKey(account.Nickname.Normalized))
            {
                return Task.FromResult(false);
            }

            _accounts.Add(account.Id.Value, account);
            _nicknames.Add(account.Nickname.Normalized, account.Id.Value);
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc />
    public Task<bool> UpdateAsync(Account account, long expectedVersion, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (!_accounts.TryGetValue(account.Id.Value, out var current) || current.Version != expectedVersion)
            {
                return Task.FromResult(false);
            }

            // Ник меняется только вместе с записью: другой аккаунт не может занять нормализованную форму.
            _nicknames.Remove(current.Nickname.Normalized);
            _nicknames[account.Nickname.Normalized] = account.Id.Value;
            _accounts[account.Id.Value] = account;
            return Task.FromResult(true);
        }
    }
}
