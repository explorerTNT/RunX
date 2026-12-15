namespace RunX.Devices.Ports;

/// <summary>
/// Граница транзакции: открыть, подтвердить, откатить. Хранилища, созданные в той же области
/// действия, что и единица работы, выполняются внутри открытой транзакции до подтверждения
/// или отката. Хранилище в памяти работает без транзакции: методы ничего не делают.
/// </summary>
public interface IDeviceUnitOfWork
{
    /// <summary>Открывает транзакцию.</summary>
    Task BeginAsync(CancellationToken cancellationToken);

    /// <summary>Подтверждает открытую транзакцию.</summary>
    Task CommitAsync(CancellationToken cancellationToken);

    /// <summary>Откатывает открытую транзакцию.</summary>
    Task RollbackAsync(CancellationToken cancellationToken);
}
