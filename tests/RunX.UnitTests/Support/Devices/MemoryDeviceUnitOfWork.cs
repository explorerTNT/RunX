using RunX.Devices.Ports;

namespace RunX.UnitTests.Support.Devices;

/// <summary>
/// Единица работы Devices в памяти без транзакции: запоминает порядок операций хранилищ
/// и границы транзакции, чтобы тест проверял, что запись прошла одной транзакцией.
/// </summary>
internal sealed class MemoryDeviceUnitOfWork : IDeviceUnitOfWork
{
    private readonly List<string> _operations = [];

    /// <summary>true, если следующий вызов <see cref="CommitAsync"/> должен бросить исключение (сбой хранилища).</summary>
    public bool FailOnCommit { get; set; }

    /// <summary>Транзакция открыта и ещё не подтверждена и не откачена.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Операции в порядке вызова: begin, записи хранилищ, commit или rollback.</summary>
    public IReadOnlyList<string> Operations => _operations;

    /// <summary>Очищает журнал, чтобы проверять операции только следующего сценария.</summary>
    public void Clear() => _operations.Clear();

    /// <summary>Добавляет запись об операции хранилища.</summary>
    public void Record(string operation) => _operations.Add(operation);

    /// <inheritdoc />
    public Task BeginAsync(CancellationToken cancellationToken)
    {
        Record("begin");
        IsOpen = true;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task CommitAsync(CancellationToken cancellationToken)
    {
        Record("commit");
        IsOpen = false;
        return FailOnCommit ? throw new InvalidOperationException("Сбой подтверждения транзакции.") : Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task RollbackAsync(CancellationToken cancellationToken)
    {
        Record("rollback");
        IsOpen = false;
        return Task.CompletedTask;
    }
}
