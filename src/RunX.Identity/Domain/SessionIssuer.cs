using RunX.Identity.Ports;

namespace RunX.Identity.Domain;

/// <summary>
/// Выдача сессии активному аккаунту: случайный идентификатор, случайный токен доступа,
/// на сервере остаётся только хеш токена. Используется входом по паролю и портом
/// <see cref="ISessionIssuer"/>, через который другие модули открывают сессии по ключу устройства.
/// </summary>
public sealed class SessionIssuer
{
    /// <summary>Попыток получить свободный случайный идентификатор сессии.</summary>
    private const int MaxIdentifierAttempts = 8;

    private readonly IAccountRepository _accounts;
    private readonly ISessionRepository _sessions;
    private readonly ITokenHasher _tokenHasher;
    private readonly ISecretGenerator _secrets;
    private readonly IIdentityClock _clock;
    private readonly TimeSpan _lifetime;

    /// <summary>Создаёт выдачу сессий.</summary>
    public SessionIssuer(
        IAccountRepository accounts,
        ISessionRepository sessions,
        ITokenHasher tokenHasher,
        ISecretGenerator secrets,
        IIdentityClock clock,
        TimeSpan sessionLifetime)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(tokenHasher);
        ArgumentNullException.ThrowIfNull(secrets);
        ArgumentNullException.ThrowIfNull(clock);
        if (sessionLifetime <= TimeSpan.Zero)
        {
            throw new ArgumentException("Срок сессии должен быть положительным.", nameof(sessionLifetime));
        }

        _accounts = accounts;
        _sessions = sessions;
        _tokenHasher = tokenHasher;
        _secrets = secrets;
        _clock = clock;
        _lifetime = sessionLifetime;
    }

    /// <summary>
    /// Создаёт сессию заданного вида для активного аккаунта. Отсутствующий или удалённый
    /// аккаунт даёт <see cref="IdentityError.AccountDeleted"/>, отключённый даёт
    /// <see cref="IdentityError.AccountDisabled"/>.
    /// </summary>
    public async Task<IdentityResult<GrantedSession>> IssueAsync(AccountId accountId, SessionKind kind, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var account = await _accounts.FindByIdAsync(accountId, cancellationToken);
        return account is null
            ? IdentityResult<GrantedSession>.Fail(IdentityError.AccountDeleted)
            : await IssueAsync(account, kind, cancellationToken);
    }

    /// <summary>
    /// Создаёт сессию заданного вида для аккаунта, прочитанного вызывающим сценарием.
    /// Состояние проверяется ещё раз, потому что аккаунт мог быть прочитан раньше.
    /// </summary>
    public Task<IdentityResult<GrantedSession>> IssueAsync(Account account, SessionKind kind, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        cancellationToken.ThrowIfCancellationRequested();

        if (account.Status == AccountStatus.Deleted)
        {
            return Task.FromResult(IdentityResult<GrantedSession>.Fail(IdentityError.AccountDeleted));
        }

        if (account.Status == AccountStatus.Disabled)
        {
            return Task.FromResult(IdentityResult<GrantedSession>.Fail(IdentityError.AccountDisabled));
        }

        return IssueCoreAsync(account, kind, cancellationToken);
    }

    // Сессия записывается с хешем токена; токен возвращается только в результате.
    private async Task<IdentityResult<GrantedSession>> IssueCoreAsync(Account account, SessionKind kind, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var sessionId = await AllocateSessionIdAsync(cancellationToken);
        var token = AccessToken.FromSecret(kind, _secrets.NextBytes(AccessToken.SecretSize));
        var tokenHash = await _tokenHasher.HashAsync(token, cancellationToken);
        var session = new Session(sessionId, account.Id, kind, tokenHash, now, now + _lifetime, null, now);
        await _sessions.AddAsync(session, cancellationToken);
        return IdentityResult<GrantedSession>.Ok(new GrantedSession(session, token));
    }

    // Идентификатор случаен: проверка закрывает коллизию с существующей сессией.
    private async Task<ulong> AllocateSessionIdAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxIdentifierAttempts; attempt++)
        {
            var id = _secrets.NextUInt64();
            if (id != 0 && await _sessions.FindByIdAsync(id, cancellationToken) is null)
            {
                return id;
            }
        }

        throw new InvalidOperationException("Генератор не выдал свободный идентификатор сессии.");
    }
}
