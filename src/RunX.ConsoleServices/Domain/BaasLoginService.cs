using RunX.ConsoleServices.Ports;
using RunX.Identity.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Вход по аккаунту устройства и привязка аккаунта устройства к аккаунту RunX
/// (<c>POST /1.0.0/login</c> и <c>/1.0.0/federation</c>). Аккаунт устройства, который
/// выдал настоящий сервер, отклоняется: RunX не хранит его пароль. Значения из запроса
/// (идентификатор, пароль, токены) в журнал не пишутся.
/// </summary>
public sealed class BaasLoginService
{
    /// <summary>Имя поставщика учётной записи в запросе привязки.</summary>
    public const string NintendoAccountIdp = "nintendoAccount";

    private readonly IBaasAccountStore _store;
    private readonly BaasTokenService _tokens;
    private readonly BaasAccountService _users;
    private readonly AccountTokenReader _reader;
    private readonly IAccountDirectory _accounts;
    private readonly IConsoleDigest _digest;
    private readonly TimeProvider _clock;
    private readonly ConsoleServicesOptions _options;

    /// <summary>Создаёт службу входа и привязки.</summary>
    public BaasLoginService(
        IBaasAccountStore store,
        BaasTokenService tokens,
        BaasAccountService users,
        AccountTokenReader reader,
        IAccountDirectory accounts,
        IConsoleDigest digest,
        TimeProvider clock,
        ConsoleServicesOptions options)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(digest);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(options);
        _store = store;
        _tokens = tokens;
        _users = users;
        _reader = reader;
        _accounts = accounts;
        _digest = digest;
        _clock = clock;
        _options = options;
    }

    /// <summary>Выполняет вход по аккаунту устройства.</summary>
    /// <param name="deviceAccountId">Идентификатор аккаунта устройства.</param>
    /// <param name="password">Пароль аккаунта устройства.</param>
    /// <param name="applicationToken">Токен приложения из запроса или null.</param>
    public async Task<BaasLoginResult> LoginAsync(string deviceAccountId, string password, string? applicationToken, CancellationToken cancellationToken)
    {
        var device = await FindDeviceAsync(deviceAccountId, password, cancellationToken);
        if (device is null)
        {
            return BaasLoginResult.Failure(BaasLoginStatus.UnknownDeviceAccount);
        }

        var user = await _users.FindUserAsync(device.UserId, cancellationToken);
        if (user is null)
        {
            return BaasLoginResult.Failure(BaasLoginStatus.UnknownDeviceAccount);
        }

        return await IssueAsync(user, device.Id, applicationToken, cancellationToken);
    }

    /// <summary>
    /// Привязывает аккаунт устройства к аккаунту RunX. По умолчанию аккаунт устройства
    /// переносится к постоянному пользователю, идентификатор которого выведен из аккаунта
    /// RunX, а временный пользователь удаляется. Настройка <see cref="ConsoleServicesOptions.FederationKeepsUserId"/>
    /// оставляет идентификатор пользователя, созданного консолью: какой вариант принимает
    /// консоль, выясняется на устройстве.
    /// </summary>
    /// <param name="deviceAccountId">Идентификатор аккаунта устройства.</param>
    /// <param name="password">Пароль аккаунта устройства.</param>
    /// <param name="identityProvider">Значение <c>idp</c> из запроса.</param>
    /// <param name="idToken">Идентификатор аккаунта сервера аккаунтов.</param>
    /// <param name="applicationToken">Токен приложения из запроса или null.</param>
    public async Task<BaasLoginResult> FederateAsync(
        string deviceAccountId,
        string password,
        string identityProvider,
        string idToken,
        string? applicationToken,
        CancellationToken cancellationToken)
    {
        var device = await FindDeviceAsync(deviceAccountId, password, cancellationToken);
        if (device is null)
        {
            return BaasLoginResult.Failure(BaasLoginStatus.UnknownDeviceAccount);
        }

        if (!string.Equals(identityProvider, NintendoAccountIdp, StringComparison.Ordinal))
        {
            return BaasLoginResult.Failure(BaasLoginStatus.InvalidIdentityProvider);
        }

        if (ReadSubject(idToken) is not { } subject)
        {
            return BaasLoginResult.Failure(BaasLoginStatus.InvalidIdToken);
        }

        if (await _accounts.FindActiveAsync(subject.AccountId, cancellationToken) is null)
        {
            return BaasLoginResult.Failure(BaasLoginStatus.InvalidIdToken);
        }

        var now = _clock.GetUtcNow();
        var current = await _users.FindUserAsync(device.UserId, cancellationToken)
            ?? BaasUser.CreateDevice(device.UserId, now);
        BaasUser linked;
        if (_options.FederationKeepsUserId)
        {
            linked = BaasAccountLink.Apply(current.WithDeviceAccount(device.Id, now), subject, _digest, now);
            await _store.SaveUserAsync(linked, cancellationToken);
        }
        else
        {
            linked = await MoveToPermanentUserAsync(device, current, subject, now, cancellationToken);
        }

        return await IssueAsync(linked, device.Id, applicationToken, cancellationToken);
    }

    // Аккаунт устройства переходит к постоянному пользователю; временный пользователь без аккаунтов удаляется.
    private async Task<BaasUser> MoveToPermanentUserAsync(
        BaasDeviceAccount device,
        BaasUser current,
        AccountTokenSubject subject,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var permanentId = ConsoleAccountIds.BaasUserId(subject.AccountId, _digest);
        var permanent = await _users.FindUserAsync(permanentId, cancellationToken)
            ?? BaasUser.CreateLinked(permanentId, subject.AccountId, subject.NintendoAccountId, ConsoleAccountIds.FriendCode(subject.AccountId, _digest), now);
        permanent = BaasAccountLink.Apply(permanent.WithDeviceAccount(device.Id, now), subject, _digest, now);
        if (!permanentId.Equals(current.Id, StringComparison.Ordinal))
        {
            var remaining = current.WithoutDeviceAccount(device.Id, now);
            if (!remaining.IsLinked && remaining.DeviceAccountIds.Count == 0)
            {
                await _store.DeleteUserAsync(current.Id, cancellationToken);
            }
            else
            {
                await _store.SaveUserAsync(remaining, cancellationToken);
            }
        }

        await _store.SaveUserAsync(permanent, cancellationToken);
        await _store.SaveDeviceAccountAsync(device.WithUser(permanentId), cancellationToken);
        return permanent;
    }

    private async Task<BaasLoginResult> IssueAsync(BaasUser user, string deviceAccountId, string? applicationToken, CancellationToken cancellationToken)
    {
        BaasApplicationClaims? application = null;
        if (applicationToken is not null)
        {
            try
            {
                application = BaasApplicationClaims.FromToken(applicationToken);
            }
            catch (FormatException)
            {
                return BaasLoginResult.Failure(BaasLoginStatus.InvalidApplicationToken);
            }
        }

        if (user.AccountId is { } accountId && await _accounts.FindActiveAsync(accountId, cancellationToken) is null)
        {
            return BaasLoginResult.Failure(BaasLoginStatus.UnavailableAccount);
        }

        // Все проверки пройдены: это успешный вход консоли, отмечаем обращение.
        await _users.TouchAsync(user, cancellationToken);
        return BaasLoginResult.Success(
            await _users.DocumentAsync(user, cancellationToken),
            _tokens.IssueUserToken(user.Id, deviceAccountId),
            _tokens.IssueIdToken(user.Id, deviceAccountId, application));
    }

    // Неизвестному идентификатору отвечает та же проверка хеша, что и известному: время ответа не выдаёт существование.
    private async Task<BaasDeviceAccount?> FindDeviceAsync(string deviceAccountId, string password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(deviceAccountId);
        ArgumentNullException.ThrowIfNull(password);
        if (!ConsoleAccountIds.IsConsoleId(deviceAccountId))
        {
            BaasDevicePasswords.Verify(_digest, password, new string('0', BaasDevicePasswords.HashLength));
            return null;
        }

        // Неизвестный аккаунт устройства принимается с предъявлённым паролем: консоль хранит его у себя
        // и не создаёт заново, а временное хранилище теряет записи при перезапуске.
        var device = await _store.FindDeviceAccountAsync(deviceAccountId, cancellationToken)
            ?? await _users.AdoptDeviceAccountAsync(deviceAccountId, password, cancellationToken);
        return device is not null && BaasDevicePasswords.Verify(_digest, password, device.PasswordHash) ? device : null;
    }

    private AccountTokenSubject? ReadSubject(string idToken)
    {
        try
        {
            return _reader.ReadUnverified(idToken);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
