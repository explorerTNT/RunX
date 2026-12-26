using RunX.Identity.Ports;

namespace RunX.Identity.Domain;

/// <summary>
/// Сценарий регистрации: проверка ника, пароля и адреса электронной почты, уникальность ника
/// без учёта регистра, запись аккаунта и учётных данных одной транзакцией. Сессия не создаётся:
/// клиент входит отдельно. Адрес электронной почты необязателен на уровне модуля: способы
/// регистрации, которые его не передают, создают аккаунт без адреса.
/// </summary>
public sealed class RegistrationService
{
    /// <summary>Попыток получить свободный случайный идентификатор аккаунта.</summary>
    private const int MaxIdentifierAttempts = 8;

    private readonly IAccountRepository _accounts;
    private readonly IPasswordRepository _passwords;
    private readonly IPasswordHasher _hasher;
    private readonly ISecretGenerator _secrets;
    private readonly IIdentityClock _clock;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdentityAudit _audit;

    /// <summary>Создаёт сценарий регистрации.</summary>
    public RegistrationService(
        IAccountRepository accounts,
        IPasswordRepository passwords,
        IPasswordHasher hasher,
        ISecretGenerator secrets,
        IIdentityClock clock,
        IIdentityUnitOfWork unitOfWork,
        IIdentityAudit audit)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(passwords);
        ArgumentNullException.ThrowIfNull(hasher);
        ArgumentNullException.ThrowIfNull(secrets);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(audit);

        _accounts = accounts;
        _passwords = passwords;
        _hasher = hasher;
        _secrets = secrets;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _audit = audit;
    }

    /// <summary>Регистрирует аккаунт с ником и паролем, без адреса электронной почты. Возвращает созданный аккаунт.</summary>
    /// <remarks>
    /// Регистрация без адреса оставлена для способов, которые его не передают (страница входа консоли,
    /// RunX Link). Когда появится восстановление пароля по адресу, оно будет недоступно таким
    /// аккаунтам, пока адрес не добавлен.
    /// Ошибки: <see cref="IdentityError.InvalidNickname"/>, <see cref="IdentityError.WeakPassword"/>,
    /// <see cref="IdentityError.NicknameTaken"/> (в том числе при конкурентной регистрации с тем же ником).
    /// </remarks>
    public Task<IdentityResult<Account>> RegisterAsync(string nicknameValue, string password, CancellationToken cancellationToken) =>
        RegisterAsync(nicknameValue, password, null, cancellationToken);

    /// <summary>Регистрирует аккаунт с ником, паролем и адресом электронной почты. Возвращает созданный аккаунт.</summary>
    /// <param name="nicknameValue">Ник в виде строки.</param>
    /// <param name="password">Пароль. В журнал не записывать.</param>
    /// <param name="email">
    /// Адрес электронной почты или null, если регистрация идёт без адреса. Не пустая строка обязана
    /// пройти проверку <see cref="EmailAddress.TryCreate"/>, иначе <see cref="IdentityError.InvalidEmail"/>.
    /// В журнал не записывать.
    /// </param>
    /// <remarks>
    /// Ошибки: <see cref="IdentityError.InvalidNickname"/>, <see cref="IdentityError.WeakPassword"/>,
    /// <see cref="IdentityError.InvalidEmail"/>, <see cref="IdentityError.NicknameTaken"/>
    /// (в том числе при конкурентной регистрации с тем же ником).
    /// </remarks>
    public async Task<IdentityResult<Account>> RegisterAsync(
        string nicknameValue,
        string password,
        string? email,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(password);
        cancellationToken.ThrowIfCancellationRequested();

        var now = _clock.UtcNow;
        if (!Nickname.TryCreate(nicknameValue, out var nickname))
        {
            return IdentityResult<Account>.Fail(IdentityError.InvalidNickname);
        }

        if (PasswordPolicy.Validate(password, nickname) is { } weak)
        {
            return IdentityResult<Account>.Fail(weak);
        }

        // null: регистрация без адреса. Иначе адрес проверяется до хеширования, как ник и пароль.
        EmailAddress address = default;
        if (email is not null && !EmailAddress.TryCreate(email, out address))
        {
            return IdentityResult<Account>.Fail(IdentityError.InvalidEmail);
        }

        // Предварительная проверка экономит хеширование; гонку закрывает хранилище в TryAddAsync.
        if (await _accounts.FindByNicknameAsync(nickname.Normalized, cancellationToken) is not null)
        {
            return IdentityResult<Account>.Fail(IdentityError.NicknameTaken);
        }

        var id = await AllocateAccountIdAsync(cancellationToken);
        var account = Account.Create(id, nickname, now, address);
        var hash = await _hasher.HashAsync(password, cancellationToken);
        var credential = new PasswordCredential(id, hash, now);

        // Аккаунт и учётные данные записываются одной транзакцией: либо обе записи, либо ни одной.
        var result = await _unitOfWork.ExecuteAsync(
            async token =>
            {
                if (!await _accounts.TryAddAsync(account, token))
                {
                    return IdentityResult<Account>.Fail(IdentityError.NicknameTaken);
                }

                await _passwords.SaveAsync(credential, token);
                return IdentityResult<Account>.Ok(account);
            },
            cancellationToken);
        if (result.IsSuccess)
        {
            await _audit.WriteAsync(IdentityAuditEvent.Registered(id, nickname, now), cancellationToken);
        }

        return result;
    }

    // Идентификатор случаен: свободный берётся с первой попытки почти всегда, проверка закрывает коллизию.
    private async Task<AccountId> AllocateAccountIdAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxIdentifierAttempts; attempt++)
        {
            var id = new AccountId(_secrets.NextUInt64());
            if (!id.IsNone && await _accounts.FindByIdAsync(id, cancellationToken) is null)
            {
                return id;
            }
        }

        throw new InvalidOperationException("Генератор не выдал свободный идентификатор аккаунта.");
    }
}
