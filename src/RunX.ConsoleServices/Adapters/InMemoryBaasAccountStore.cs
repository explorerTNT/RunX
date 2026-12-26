using RunX.ConsoleServices.Domain;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Пользователи консоли, аккаунты устройства и каналы уведомлений в памяти процесса.
/// Временное решение на время, пока нет хранилища на PostgreSQL: после остановки процесса
/// консоли привязываются заново. Число записей ограничено, чтобы поток запросов не занял
/// всю память. Потокобезопасно.
/// </summary>
public sealed class InMemoryBaasAccountStore : IBaasAccountStore
{
    /// <summary>Наибольшее число пользователей в памяти. При превышении самые давно изменённые вытесняются.</summary>
    public const int MaxUsers = 1_000_000;

    /// <summary>Наибольшее число каналов уведомлений в памяти.</summary>
    public const int MaxPushChannels = 1_000_000;

    private readonly object _gate = new();
    private readonly Dictionary<string, BaasDeviceAccount> _devices = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BaasUser> _users = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BaasPushChannel> _pushChannels = new(StringComparer.Ordinal);

    /// <summary>Число пользователей в памяти.</summary>
    public int UserCount
    {
        get
        {
            lock (_gate)
            {
                return _users.Count;
            }
        }
    }

    /// <summary>Число аккаунтов устройства в памяти.</summary>
    public int DeviceCount
    {
        get
        {
            lock (_gate)
            {
                return _devices.Count;
            }
        }
    }

    /// <inheritdoc />
    public Task<BaasDeviceAccount?> FindDeviceAccountAsync(string deviceAccountId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(deviceAccountId);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_devices.GetValueOrDefault(deviceAccountId));
        }
    }

    /// <inheritdoc />
    public Task<bool> TryAddDeviceAccountAsync(BaasDeviceAccount account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_devices.ContainsKey(account.Id))
            {
                return Task.FromResult(false);
            }

            _devices.Add(account.Id, account);
            Trim(_devices, account => account.CreatedAt);
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc />
    public Task SaveDeviceAccountAsync(BaasDeviceAccount account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _devices[account.Id] = account;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteDeviceAccountAsync(string deviceAccountId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(deviceAccountId);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _devices.Remove(deviceAccountId);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<BaasUser?> FindUserAsync(string userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userId);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_users.GetValueOrDefault(userId));
        }
    }

    /// <inheritdoc />
    public Task<bool> TryAddUserAsync(BaasUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_users.ContainsKey(user.Id))
            {
                return Task.FromResult(false);
            }

            _users.Add(user.Id, user);
            Trim(_users, candidate => candidate.UpdatedAt);
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc />
    public Task SaveUserAsync(BaasUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _users[user.Id] = user;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> DeleteUserAsync(string userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userId);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_users.Remove(userId));
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BaasUser>> ListUsersAsync(int offset, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            // Порядок словаря не гарантирован, поэтому сортируем по идентификатору: страницы не пересекаются.
            return Task.FromResult<IReadOnlyList<BaasUser>>(
                _users.OrderBy(pair => pair.Key, StringComparer.Ordinal).Skip(offset).Take(limit).Select(pair => pair.Value).ToArray());
        }
    }

    /// <inheritdoc />
    public Task<BaasPushChannel?> FindPushChannelAsync(string userId, string deviceAccountId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userId);
        ArgumentNullException.ThrowIfNull(deviceAccountId);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_pushChannels.GetValueOrDefault(ChannelKey(userId, deviceAccountId)));
        }
    }

    /// <inheritdoc />
    public Task SavePushChannelAsync(BaasPushChannel channel, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(channel);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _pushChannels[ChannelKey(channel.UserId, channel.DeviceAccountId)] = channel;
            if (_pushChannels.Count > MaxPushChannels)
            {
                var oldest = _pushChannels.MinBy(pair => pair.Value.UpdatedAt);
                if (oldest.Value is not null)
                {
                    _pushChannels.Remove(oldest.Key);
                }
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> DeletePushChannelAsync(string userId, string deviceAccountId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userId);
        ArgumentNullException.ThrowIfNull(deviceAccountId);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_pushChannels.Remove(ChannelKey(userId, deviceAccountId)));
        }
    }

    private static string ChannelKey(string userId, string deviceAccountId) => userId + "/" + deviceAccountId;

    // Предел памяти: уходят самые давно созданные или изменённые записи.
    private static void Trim<TValue>(Dictionary<string, TValue> items, Func<TValue, DateTimeOffset> age)
    {
        while (items.Count > MaxUsers)
        {
            var oldest = items.MinBy(pair => age(pair.Value));
            if (oldest.Value is null)
            {
                return;
            }

            items.Remove(oldest.Key);
        }
    }
}
