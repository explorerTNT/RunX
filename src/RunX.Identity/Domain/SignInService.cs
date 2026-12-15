using RunX.Identity.Ports;

namespace RunX.Identity.Domain;

/// <summary>
/// Сценарий входа по нику и паролю. Неизвестный ник и неверный пароль дают одну ошибку
/// и сопоставимое время: для неизвестного ника пароль проверяется по заранее заготовленному
/// хешу. Состояние аккаунта проверяется после пароля, чтобы отключённый аккаунт не выдал себя.
/// </summary>
public sealed class SignInService
{
    private readonly IAccountRepository _accounts;
    private readonly IPasswordRepository _passwords;
    private readonly IPasswordHasher _hasher;
    private readonly SessionIssuer _issuer;
    private readonly IIdentityAudit _audit;
    private readonly IIdentityClock _clock;
    private readonly Lazy<Task<PasswordHash>> _dummyHash;

    /// <summary>Создаёт сценарий входа.</summary>
    public SignInService(
        IAccountRepository accounts,
        IPasswordRepository passwords,
        IPasswordHasher hasher,
        ISecretGenerator secrets,
        SessionIssuer issuer,
        IIdentityClock clock,
        IIdentityAudit audit)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(passwords);
        ArgumentNullException.ThrowIfNull(hasher);
        ArgumentNullException.ThrowIfNull(secrets);
        ArgumentNullException.ThrowIfNull(issuer);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(audit);

        _accounts = accounts;
        _passwords = passwords;
        _hasher = hasher;
        _issuer = issuer;
        _clock = clock;
        _audit = audit;

        // Заготовленный хеш считается один раз, при первом входе, по текущим параметрам.
        var dummyPassword = Convert.ToBase64String(secrets.NextBytes(AccessToken.SecretSize));
        _dummyHash = new Lazy<Task<PasswordHash>>(
            () => hasher.HashAsync(dummyPassword, CancellationToken.None).AsTask());
    }

    /// <summary>
    /// Выполняет вход и возвращает аккаунт с выданной сессией и токеном доступа.
    /// Ник в неправильной форме обрабатывается как неизвестный.
    /// </summary>
    /// <remarks>
    /// Ошибки: <see cref="IdentityError.InvalidCredentials"/> (неизвестный ник или неверный пароль),
    /// <see cref="IdentityError.AccountDeleted"/>, <see cref="IdentityError.AccountDisabled"/>.
    /// </remarks>
    public async Task<IdentityResult<SignInResult>> SignInAsync(string nicknameValue, string password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(password);
        cancellationToken.ThrowIfCancellationRequested();
        var now = _clock.UtcNow;

        Nickname.TryCreate(nicknameValue, out var nickname);
        var account = nickname.IsEmpty ? null : await _accounts.FindByNicknameAsync(nickname.Normalized, cancellationToken);
        var credential = account is null ? null : await _passwords.FindByAccountIdAsync(account.Id, cancellationToken);

        // Пароль проверяется и тогда, когда аккаунт или его данные не найдены: по заготовленному хешу.
        var hash = credential?.Hash ?? await _dummyHash.Value;
        var verified = await _hasher.VerifyAsync(password, hash, cancellationToken);
        if (account is null || credential is null || !verified)
        {
            return await FailAsync(IdentityError.InvalidCredentials, account, nickname, now, cancellationToken);
        }

        // Состояние аккаунта проверяется только после пароля.
        if (account.Status == AccountStatus.Deleted)
        {
            return await FailAsync(IdentityError.AccountDeleted, account, nickname, now, cancellationToken);
        }

        if (account.Status == AccountStatus.Disabled)
        {
            return await FailAsync(IdentityError.AccountDisabled, account, nickname, now, cancellationToken);
        }

        // Хеш по устаревшим параметрам пересчитывается при успешном входе; сам пароль не меняется.
        if (await _hasher.IsOutdatedAsync(credential.Hash, cancellationToken))
        {
            var rehashed = await _hasher.HashAsync(password, cancellationToken);
            await _passwords.SaveAsync(new PasswordCredential(account.Id, rehashed, credential.ChangedAt), cancellationToken);
        }

        var issued = await _issuer.IssueAsync(account, SessionKind.User, cancellationToken);
        if (issued.IsError)
        {
            return await FailAsync(issued.Error!.Value, account, nickname, now, cancellationToken);
        }

        await _audit.WriteAsync(
            IdentityAuditEvent.SignInSucceeded(account.Id, account.Nickname, SessionKind.User, issued.Value.Session.Id, now),
            cancellationToken);
        return IdentityResult<SignInResult>.Ok(new SignInResult(account, issued.Value));
    }

    // Отказ входа попадает в аудит без пароля и токена. Ник передаётся, если он прошёл проверку формы.
    private async Task<IdentityResult<SignInResult>> FailAsync(
        IdentityError error,
        Account? account,
        Nickname nickname,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await _audit.WriteAsync(
            IdentityAuditEvent.SignInFailed(error, now, account?.Id, nickname.IsEmpty ? null : nickname),
            cancellationToken);
        return IdentityResult<SignInResult>.Fail(error);
    }
}
