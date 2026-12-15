using RunX.Devices.Ports;

namespace RunX.Devices;

/// <summary>
/// Набор хранилищ Devices, которые подключаются к модулю: устройства, вызовы, учёт сессий
/// устройств и граница транзакции. Реализации живут в инфраструктуре или в тестах.
/// </summary>
/// <param name="Devices">Хранилище устройств.</param>
/// <param name="Challenges">Хранилище вызовов.</param>
/// <param name="Sessions">Учёт сессий, выданных устройствам.</param>
/// <param name="UnitOfWork">Граница транзакции.</param>
public sealed record DevicesStores(
    IDeviceRepository Devices,
    IDeviceChallengeStore Challenges,
    IDeviceSessionStore Sessions,
    IDeviceUnitOfWork UnitOfWork);
