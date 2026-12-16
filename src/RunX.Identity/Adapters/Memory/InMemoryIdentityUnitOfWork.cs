using RunX.Identity.Ports;

namespace RunX.Identity.Adapters.Memory;

/// <summary>
/// Граница транзакции в памяти: ничего не делает. Записи хранилищ применяются сразу
/// и не откатываются. Временная реализация на время, пока в RunX.Infrastructure
/// нет хранилища на PostgreSQL с настоящими транзакциями.
/// </summary>
public sealed class InMemoryIdentityUnitOfWork : IIdentityUnitOfWork
{
    /// <inheritdoc />
    public Task BeginAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task RollbackAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
