using RunX.Protocol.Ports;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Принятое транспортное соединение и задача, которая держит его открытым.
/// </summary>
/// <param name="Connection">Задача, возвращающая принятое соединение.</param>
/// <param name="Hold">Задача-держатель: соединение живёт, пока она не завершена.</param>
internal sealed record AcceptedConnection(
    Task<ITransportConnection> Connection,
    TaskCompletionSource Hold)
{
    /// <summary>Отпускает соединение: транспорт закрывает его.</summary>
    public void Release() => Hold.TrySetResult();
}
