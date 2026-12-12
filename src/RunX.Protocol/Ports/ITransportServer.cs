namespace RunX.Protocol.Ports;

/// <summary>
/// Порт сервера транспорта: принимает соединения и передаёт каждое обработчику ядра.
/// </summary>
public interface ITransportServer : IAsyncDisposable
{
    /// <summary>
    /// Начинает приём соединений. Для каждого принятого соединения вызывается <paramref name="handler"/>:
    /// он работает, пока соединение живо, и получает токен, который отменяется при остановке сервера.
    /// Ошибка привязки к адресу бросается этим методом.
    /// </summary>
    Task StartAsync(Func<ITransportConnection, CancellationToken, Task> handler, CancellationToken cancellationToken);

    /// <summary>
    /// Прекращает приём новых соединений и отменяет токены уже принятых.
    /// Повторный вызов для остановленного сервера ничего не делает.
    /// </summary>
    Task StopAsync(CancellationToken cancellationToken);
}
