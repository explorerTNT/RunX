using System.Net;
using System.Security.Cryptography.X509Certificates;
using RunX.Protocol;
using RunX.Protocol.Adapters;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Транспорт без сервера соединений: тесты PROXY-протокола перехватывают само транспортное
/// соединение, чтобы проверить его адрес и обмен данными.
/// </summary>
internal static class CaptureTransport
{
    /// <summary>
    /// Запускает транспорт, который отдаёт первое принятое соединение тесту и держит
    /// его открытым, пока тест не отпустит.
    /// </summary>
    public static async Task<(WebSocketTransportServer Transport, IPEndPoint EndPoint, AcceptedConnection Accepted)> StartAsync(
        X509Certificate2 certificate,
        ProxyProtocolOptions proxyProtocol)
    {
        var transport = (WebSocketTransportServer)ProtocolModule.CreateWebSocketTransport(
            new WebSocketTransportOptions
            {
                EndPoint = new IPEndPoint(IPAddress.Loopback, 0),
                Certificate = certificate,
                ProxyProtocol = proxyProtocol,
            },
            new CapturingLog());

        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var connection = new TaskCompletionSource<ITransportConnection>(TaskCreationOptions.RunContinuationsAsynchronously);
        await transport.StartAsync(
            (accepted, _) =>
            {
                connection.TrySetResult(accepted);
                return hold.Task;
            },
            CancellationToken.None);
        return (transport, (IPEndPoint)transport.LocalEndPoint!, new AcceptedConnection(connection.Task, hold));
    }
}
