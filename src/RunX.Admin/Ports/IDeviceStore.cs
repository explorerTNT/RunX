using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>
/// Порт хранилища устройств. Когда модуль <c>RunX.Devices</c> готов, адаптер обращается к нему.
/// </summary>
public interface IDeviceStore
{
    /// <summary>Возвращает устройство или null, если оно не найдено.</summary>
    Task<Device?> GetAsync(Guid deviceId, CancellationToken cancellationToken);

    /// <summary>Возвращает страницу списка устройств, от новых к старым.</summary>
    Task<Page<Device>> ListAsync(PageRequest page, CancellationToken cancellationToken);

    /// <summary>Всего устройств.</summary>
    Task<int> CountAsync(CancellationToken cancellationToken);

    /// <summary>Отозванных устройств.</summary>
    Task<int> CountRevokedAsync(CancellationToken cancellationToken);

    /// <summary>Сохраняет устройство: новое добавляется, существующее заменяется по идентификатору.</summary>
    Task UpsertAsync(Device device, CancellationToken cancellationToken);
}
