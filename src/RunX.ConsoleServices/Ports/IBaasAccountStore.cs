using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Ports;

/// <summary>
/// Порт хранилища сервера аккаунтов консоли: аккаунты устройства, пользователи консоли
/// и каналы уведомлений. Аккаунт устройства ищется по идентификатору, пользователь
/// по идентификатору; регистрация нового идентификатора отклоняется, если он занят.
/// </summary>
/// <remarks>
/// Временная реализация хранит всё в памяти процесса. Боевая реализация будет
/// в RunX.Infrastructure на PostgreSQL.
/// </remarks>
public interface IBaasAccountStore
{
    /// <summary>Возвращает аккаунт устройства по идентификатору или null.</summary>
    Task<BaasDeviceAccount?> FindDeviceAccountAsync(string deviceAccountId, CancellationToken cancellationToken);

    /// <summary>Добавляет аккаунт устройства. Возвращает false, если идентификатор уже занят.</summary>
    Task<bool> TryAddDeviceAccountAsync(BaasDeviceAccount account, CancellationToken cancellationToken);

    /// <summary>Сохраняет аккаунт устройства, заменяя прежнюю запись (перенос к пользователю).</summary>
    Task SaveDeviceAccountAsync(BaasDeviceAccount account, CancellationToken cancellationToken);

    /// <summary>Удаляет аккаунт устройства. Отсутствующий аккаунт не считается ошибкой.</summary>
    Task DeleteDeviceAccountAsync(string deviceAccountId, CancellationToken cancellationToken);

    /// <summary>Возвращает пользователя консоли по идентификатору или null.</summary>
    Task<BaasUser?> FindUserAsync(string userId, CancellationToken cancellationToken);

    /// <summary>Добавляет пользователя. Возвращает false, если идентификатор уже занят.</summary>
    Task<bool> TryAddUserAsync(BaasUser user, CancellationToken cancellationToken);

    /// <summary>Сохраняет пользователя, заменяя прежнюю запись.</summary>
    Task SaveUserAsync(BaasUser user, CancellationToken cancellationToken);

    /// <summary>Удаляет пользователя. Возвращает false, если его нет.</summary>
    Task<bool> DeleteUserAsync(string userId, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает страницу пользователей по возрастанию идентификатора: пропускает
    /// <paramref name="offset"/> записей и отдаёт до <paramref name="limit"/> записей.
    /// Нужно обзорным страницам (панель администратора), которые не знают идентификаторов.
    /// </summary>
    Task<IReadOnlyList<BaasUser>> ListUsersAsync(int offset, int limit, CancellationToken cancellationToken);

    /// <summary>Возвращает канал уведомлений или null.</summary>
    Task<BaasPushChannel?> FindPushChannelAsync(string userId, string deviceAccountId, CancellationToken cancellationToken);

    /// <summary>Сохраняет канал уведомлений, заменяя прежнюю запись.</summary>
    Task SavePushChannelAsync(BaasPushChannel channel, CancellationToken cancellationToken);

    /// <summary>Удаляет канал уведомлений. Возвращает false, если его нет.</summary>
    Task<bool> DeletePushChannelAsync(string userId, string deviceAccountId, CancellationToken cancellationToken);
}
