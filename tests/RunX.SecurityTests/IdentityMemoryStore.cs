using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.SecurityTests;

/// <summary>
/// Хранилище Identity в памяти для проверок безопасности: аккаунты, учётные данные,
/// сессии и транзакция без реальной работы. Не потокобезопасно.
/// </summary>
internal sealed class IdentityMemoryStore :
    IAccountRepository,
    IPasswordRepository,
    ISessionRepository,
    IIdentityUnitOfWork
{
    private readonly List<Account> _accounts = [];
    private readonly Dictionary<AccountId, PasswordCredential> _credentials = [];
    private readonly List<Session> _sessions = [];

    /// <summary>Сохранённые сессии.</summary>
    public IReadOnlyList<Session> Sessions => _sessions;

    /// <inheritdoc />
    public Task<Account?> FindByIdAsync(AccountId accountId, CancellationToken cancellationToken) =>
        Task.FromResult(_accounts.FirstOrDefault(account => account.Id == accountId));

    /// <inheritdoc />
    public Task<Account?> FindByNicknameAsync(string normalizedNickname, CancellationToken cancellationToken) =>
        Task.FromResult(_accounts.FirstOrDefault(account => account.Nickname.Normalized == normalizedNickname));

    /// <inheritdoc />
    public Task<IReadOnlyList<Account>> ListAsync(int offset, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Account>>(_accounts.Skip(offset).Take(limit).ToArray());

    /// <inheritdoc />
    public Task<bool> TryAddAsync(Account account, CancellationToken cancellationToken)
    {
        if (_accounts.Any(existing => existing.Id == account.Id || existing.Nickname == account.Nickname))
        {
            return Task.FromResult(false);
        }

        _accounts.Add(account);
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task<bool> UpdateAsync(Account account, long expectedVersion, CancellationToken cancellationToken)
    {
        var index = _accounts.FindIndex(existing => existing.Id == account.Id);
        if (index < 0 || _accounts[index].Version != expectedVersion)
        {
            return Task.FromResult(false);
        }

        _accounts[index] = account;
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task<PasswordCredential?> FindByAccountIdAsync(AccountId accountId, CancellationToken cancellationToken) =>
        Task.FromResult(_credentials.GetValueOrDefault(accountId));

    /// <inheritdoc />
    public Task SaveAsync(PasswordCredential credential, CancellationToken cancellationToken)
    {
        _credentials[credential.AccountId] = credential;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        _credentials.Remove(accountId);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task AddAsync(Session session, CancellationToken cancellationToken)
    {
        _sessions.Add(session);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<Session?> FindByIdAsync(ulong sessionId, CancellationToken cancellationToken) =>
        Task.FromResult(_sessions.FirstOrDefault(session => session.Id == sessionId));

    /// <inheritdoc />
    public Task<Session?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        Task.FromResult(_sessions.FirstOrDefault(session => session.TokenHash == tokenHash));

    /// <inheritdoc />
    public Task UpdateActivityAsync(ulong sessionId, DateTimeOffset lastActivityAt, CancellationToken cancellationToken)
    {
        var index = _sessions.FindIndex(session => session.Id == sessionId);
        if (index >= 0)
        {
            _sessions[index] = _sessions[index].Touch(lastActivityAt);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> RevokeAsync(ulong sessionId, DateTimeOffset revokedAt, CancellationToken cancellationToken)
    {
        var index = _sessions.FindIndex(session => session.Id == sessionId);
        if (index < 0 || _sessions[index].IsRevoked)
        {
            return Task.FromResult(false);
        }

        _sessions[index] = _sessions[index].Revoke(revokedAt);
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task<int> RevokeAllAsync(AccountId accountId, DateTimeOffset revokedAt, CancellationToken cancellationToken) =>
        Task.FromResult(RevokeWhere(session => session.AccountId == accountId, revokedAt));

    /// <inheritdoc />
    public Task<int> RevokeAllExceptAsync(AccountId accountId, ulong keptSessionId, DateTimeOffset revokedAt, CancellationToken cancellationToken) =>
        Task.FromResult(RevokeWhere(session => session.AccountId == accountId && session.Id != keptSessionId, revokedAt));

    /// <inheritdoc />
    public Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var expired = _sessions.Where(session => session.IsExpiredAt(now)).ToList();
        foreach (var session in expired)
        {
            _sessions.Remove(session);
        }

        return Task.FromResult(expired.Count);
    }

    /// <inheritdoc />
    public Task BeginAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task RollbackAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private int RevokeWhere(Func<Session, bool> predicate, DateTimeOffset revokedAt)
    {
        var count = 0;
        for (var index = 0; index < _sessions.Count; index++)
        {
            if (!_sessions[index].IsRevoked && predicate(_sessions[index]))
            {
                _sessions[index] = _sessions[index].Revoke(revokedAt);
                count++;
            }
        }

        return count;
    }
}
