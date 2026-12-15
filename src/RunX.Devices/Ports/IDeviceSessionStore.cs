using RunX.Devices.Domain;

namespace RunX.Devices.Ports;

/// <summary>
/// Порт учёта сессий, выданных устройству при входе по ключу. Identity не связывает сессию
/// с устройством, поэтому Devices запоминает идентификаторы выданных сессий сам: при отзыве
/// устройства они читаются и отзываются через <c>ISessionIssuer.RevokeAsync</c>.
/// </summary>
/// <remarks>
/// Записи не удаляются при отзыве или истечении сессии: отзыв неизвестной сессии ничего
/// не делает, а очистка записей о давно истёкших сессиях остаётся хранилищу.
/// </remarks>
public interface IDeviceSessionStore
{
    /// <summary>Запоминает, что сессия выдана устройству. Повторная запись той же сессии ничего не меняет.</summary>
    Task AddAsync(DeviceId deviceId, ulong sessionId, CancellationToken cancellationToken);

    /// <summary>Возвращает идентификаторы всех сессий, выданных устройству, в порядке выдачи.</summary>
    Task<IReadOnlyList<ulong>> ListAsync(DeviceId deviceId, CancellationToken cancellationToken);
}
