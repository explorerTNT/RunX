using System.Text.Json;
using RunX.ConsoleServices.Ports;
using RunX.Identity.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Пользователи консоли на сервере аккаунтов консоли: создание пользователя с первым
/// аккаунтом устройства, чтение, изменение полей консолью, привязка и каналы уведомлений.
/// Ник привязанного пользователя всегда берётся из аккаунта RunX: консоль не может
/// его подменить изменением.
/// </summary>
public sealed class BaasAccountService
{
    /// <summary>Попыток получить свободные случайные идентификаторы при создании.</summary>
    public const int MaxIdentifierAttempts = 4;

    /// <summary>Длина случайного идентификатора в байтах: 8 байт дают 16 шестнадцатеричных цифр.</summary>
    public const int IdentifierBytes = 8;

    private readonly IBaasAccountStore _store;
    private readonly AccountTokenReader _reader;
    private readonly IAccountDirectory _accounts;
    private readonly IConsoleRandom _random;
    private readonly IConsoleDigest _digest;
    private readonly TimeProvider _clock;

    /// <summary>Создаёт службу пользователей консоли.</summary>
    public BaasAccountService(
        IBaasAccountStore store,
        AccountTokenReader reader,
        IAccountDirectory accounts,
        IConsoleRandom random,
        IConsoleDigest digest,
        TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(digest);
        ArgumentNullException.ThrowIfNull(clock);
        _store = store;
        _reader = reader;
        _accounts = accounts;
        _random = random;
        _digest = digest;
        _clock = clock;
    }

    /// <summary>Создаёт пользователя консоли с первым аккаунтом устройства. Пароль аккаунта показывается один раз.</summary>
    public async Task<BaasCreatedUser> CreateUserAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Идентификаторы случайны: свободные получаются с первой попытки почти всегда.
        for (var attempt = 0; attempt < MaxIdentifierAttempts; attempt++)
        {
            var now = _clock.GetUtcNow();
            var userId = NewIdentifier();
            var password = BaasDevicePasswords.New(_random);
            var device = new BaasDeviceAccount(NewIdentifier(), BaasDevicePasswords.Hash(_digest, password), userId, now);
            var user = BaasUser.CreateDevice(userId, now).WithDeviceAccount(device.Id, now);
            if (!await _store.TryAddUserAsync(user, cancellationToken))
            {
                continue;
            }

            if (await _store.TryAddDeviceAccountAsync(device, cancellationToken))
            {
                return new BaasCreatedUser(user, device.Id, password);
            }

            await _store.DeleteUserAsync(userId, cancellationToken);
        }

        throw new InvalidOperationException("Генератор не выдал свободные идентификаторы пользователя консоли.");
    }

    /// <summary>
    /// Принимает аккаунт устройства, которого сервер не знает: создаёт его с предъявлённым паролем
    /// и новым пользователем консоли. Так консоль продолжает работу после потери временного
    /// хранилища: она уже сохранила у себя выданные реквизиты и не станет создавать аккаунт заново.
    /// Чужой существующий аккаунт так не захватить: для существующих записей пароль проверяется как раньше.
    /// </summary>
    public async Task<BaasDeviceAccount?> AdoptDeviceAccountAsync(string deviceAccountId, string password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(deviceAccountId);
        ArgumentNullException.ThrowIfNull(password);
        cancellationToken.ThrowIfCancellationRequested();
        if (!ConsoleAccountIds.IsConsoleId(deviceAccountId)
            || await _store.FindDeviceAccountAsync(deviceAccountId, cancellationToken) is not null)
        {
            return null;
        }

        var now = _clock.GetUtcNow();
        var userId = NewIdentifier();
        var device = new BaasDeviceAccount(deviceAccountId, BaasDevicePasswords.Hash(_digest, password), userId, now);
        var user = BaasUser.CreateDevice(userId, now).WithDeviceAccount(device.Id, now);
        if (!await _store.TryAddUserAsync(user, cancellationToken))
        {
            return null;
        }
        if (await _store.TryAddDeviceAccountAsync(device, cancellationToken))
        {
            return device;
        }
        await _store.DeleteUserAsync(userId, cancellationToken);
        return null;
    }

    /// <summary>Возвращает пользователя по идентификатору или null.</summary>
    public Task<BaasUser?> FindUserAsync(string userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userId);
        return ConsoleAccountIds.IsConsoleId(userId) ? _store.FindUserAsync(userId, cancellationToken) : Task.FromResult<BaasUser?>(null);
    }

    /// <summary>Применяет изменение полей консолью. Формат изменения описан в <see cref="BaasUserPatch"/>.</summary>
    /// <exception cref="FormatException">Изменение некорректно.</exception>
    public async Task<BaasUser?> PatchUserAsync(string userId, JsonElement patch, CancellationToken cancellationToken)
    {
        var user = await FindUserAsync(userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var updated = BaasUserPatch.Apply(user, patch, _clock.GetUtcNow());
        await _store.SaveUserAsync(updated, cancellationToken);
        return updated;
    }

    /// <summary>Привязывает пользователя к аккаунту RunX по токену сервера аккаунтов, не меняя аккаунты устройства.</summary>
    /// <exception cref="FormatException">Токен недействителен.</exception>
    public async Task<BaasUser?> LinkAsync(string userId, string idToken, CancellationToken cancellationToken)
    {
        var user = await FindUserAsync(userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var subject = _reader.ReadUnverified(idToken);
        if (await _accounts.FindActiveAsync(subject.AccountId, cancellationToken) is null)
        {
            throw new FormatException("Аккаунт RunX недоступен.");
        }

        var linked = BaasAccountLink.Apply(user, subject, _digest, _clock.GetUtcNow());
        await _store.SaveUserAsync(linked, cancellationToken);
        return linked;
    }

    /// <summary>Отсоединяет аккаунт устройства от пользователя.</summary>
    public async Task<BaasUser?> RemoveDeviceAccountAsync(string userId, string deviceAccountId, CancellationToken cancellationToken)
    {
        var user = await FindUserAsync(userId, cancellationToken);
        if (user is null || !user.DeviceAccountIds.Contains(deviceAccountId, StringComparer.Ordinal))
        {
            return null;
        }

        await _store.DeleteDeviceAccountAsync(deviceAccountId, cancellationToken);
        var updated = user.WithoutDeviceAccount(deviceAccountId, _clock.GetUtcNow());
        await _store.SaveUserAsync(updated, cancellationToken);
        return updated;
    }

    /// <summary>Сохраняет канал уведомлений и возвращает его для ответа консоли.</summary>
    public async Task<BaasPushChannel> SavePushChannelAsync(
        string userId,
        string deviceAccountId,
        string service,
        string deviceToken,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(service);
        ArgumentException.ThrowIfNullOrEmpty(deviceToken);

        var now = _clock.GetUtcNow();
        var existing = await _store.FindPushChannelAsync(userId, deviceAccountId, cancellationToken);
        var channel = existing?.WithToken(service, deviceToken, now)
            ?? new BaasPushChannel(userId, deviceAccountId, service, deviceToken, now, now);
        await _store.SavePushChannelAsync(channel, cancellationToken);
        return channel;
    }

    /// <summary>Возвращает канал уведомлений или null.</summary>
    public Task<BaasPushChannel?> FindPushChannelAsync(string userId, string deviceAccountId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userId);
        ArgumentNullException.ThrowIfNull(deviceAccountId);
        return _store.FindPushChannelAsync(userId, deviceAccountId, cancellationToken);
    }

    /// <summary>Удаляет канал уведомлений. Отсутствующий канал не считается ошибкой.</summary>
    public async Task RemovePushChannelAsync(string userId, string deviceAccountId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userId);
        ArgumentNullException.ThrowIfNull(deviceAccountId);
        await _store.DeletePushChannelAsync(userId, deviceAccountId, cancellationToken);
    }

    /// <summary>Собирает объект пользователя для ответа: у привязанного пользователя ник аккаунта RunX.</summary>
    public async Task<IReadOnlyDictionary<string, object>> DocumentAsync(BaasUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var nickname = user.AttributeString("nickname", string.Empty);
        if (user.AccountId is { } accountId)
        {
            nickname = (await _accounts.FindActiveAsync(accountId, cancellationToken))?.Nickname ?? nickname;
        }

        return BaasUserDocument.From(user, nickname);
    }

    /// <summary>Собирает объект пользователя по идентификатору или null, если пользователя нет.</summary>
    public async Task<IReadOnlyDictionary<string, object>?> DocumentAsync(string userId, CancellationToken cancellationToken)
    {
        if (await FindUserAsync(userId, cancellationToken) is not { } user)
        {
            return null;
        }

        // Чтение профиля консолью: успешный запрос пользователя, отмечается как обращение.
        await TouchAsync(user, cancellationToken);
        return await DocumentAsync(user, cancellationToken);
    }

    /// <summary>
    /// Отмечает успешный вход или запрос консоли: обновляет время последнего обращения, если оно
    /// устарело на <see cref="BaasUser.LastSeenInterval"/>. Пока отметка свежая, хранилище не пишется.
    /// </summary>
    public async Task TouchAsync(BaasUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var touched = user.Touch(_clock.GetUtcNow());
        if (!ReferenceEquals(touched, user))
        {
            await _store.SaveUserAsync(touched, cancellationToken);
        }
    }

    private string NewIdentifier() => Convert.ToHexStringLower(_random.NextBytes(IdentifierBytes));
}
