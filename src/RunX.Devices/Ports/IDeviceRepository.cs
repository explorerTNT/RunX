using RunX.Devices.Domain;
using RunX.Identity.Domain;

namespace RunX.Devices.Ports;

/// <summary>
/// Порт хранилища устройств. Ключ уникален во всей системе навсегда: запись с ключом
/// отозванного устройства тоже считается занятой, поэтому повторно привязать тот же ключ
/// нельзя. Добавление с проверкой лимита выполняется в одной транзакции с записью.
/// </summary>
public interface IDeviceRepository
{
    /// <summary>Находит устройство по идентификатору или возвращает null.</summary>
    Task<Device?> FindByIdAsync(DeviceId deviceId, CancellationToken cancellationToken);

    /// <summary>Находит устройство по байтам открытого ключа, в том числе отозванное, или возвращает null.</summary>
    Task<Device?> FindByKeyAsync(ReadOnlyMemory<byte> publicKeySpki, CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет устройство, если его ключ и идентификатор свободны и у владельца ещё не достигнут
    /// лимит <paramref name="maxDevicesPerAccount"/> (отозванные устройства не считаются).
    /// Возвращает null, если устройство добавлено, иначе причину отказа: <see cref="DevicesError.KeyAlreadyUsed"/>,
    /// <see cref="DevicesError.DeviceLimitReached"/> или <see cref="DevicesError.ConcurrencyConflict"/>
    /// (идентификатор занят). Вызывается внутри открытой транзакции единицы работы, поэтому
    /// проверка лимита и запись атомарны относительно других привязок.
    /// </summary>
    Task<DevicesError?> TryAddAsync(Device device, int maxDevicesPerAccount, CancellationToken cancellationToken);

    /// <summary>
    /// Обновляет время последней активности устройства. Не меняет время отзыва и никогда
    /// не отменяет отзыв, сделанный конкурентно.
    /// </summary>
    Task UpdateActivityAsync(DeviceId deviceId, DateTimeOffset lastActivityAt, CancellationToken cancellationToken);

    /// <summary>
    /// Отзывает устройство, если оно существует и ещё не отозвано. Возвращает true, если отзыв
    /// выполнен этим вызовом; false, если устройства нет или оно отозвано ранее.
    /// </summary>
    Task<bool> RevokeAsync(DeviceId deviceId, DateTimeOffset revokedAt, CancellationToken cancellationToken);

    /// <summary>Возвращает все устройства аккаунта, включая отозванные.</summary>
    Task<IReadOnlyList<Device>> ListByOwnerAsync(AccountId ownerId, CancellationToken cancellationToken);
}
