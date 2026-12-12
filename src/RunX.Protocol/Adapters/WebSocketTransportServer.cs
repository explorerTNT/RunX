using System.Net;
using System.Net.Sockets;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Сервер транспорта WebSocket поверх TLS: принимает TCP-соединения через TcpListener,
/// при необходимости читает PROXY-заголовок, проводит TLS через SslStream и рукопожатие
/// WebSocket, после чего передаёт соединение обработчику ядра.
/// </summary>
/// <remarks>
/// Каждый пакет уходит одним двоичным сообщением, входящие двоичные сообщения читаются
/// порциями. ALPN предлагает только HTTP/1.1: рукопожатие WebSocket является запросом
/// HTTP/1.1 Upgrade.
/// </remarks>
public sealed class WebSocketTransportServer : ITransportServer
{
    private const int AcceptRetryDelayMilliseconds = 100;

    private readonly object _lifecycleGate = new();
    private readonly WebSocketTransportOptions _options;
    private readonly IReadOnlyList<TrustedProxyNetwork> _trustedProxies;
    private readonly IProtocolLog _log;
    private TcpListener? _listener;
    private CancellationTokenSource? _stopCts;
    private Task? _acceptLoop;

    /// <summary>Создаёт сервер транспорта. Ошибки в адресах доверенных прокси бросаются здесь.</summary>
    public WebSocketTransportServer(WebSocketTransportOptions options, IProtocolLog log)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(log);

        if (options.HandshakeTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(options.HandshakeTimeout), "Таймаут рукопожатия должен быть больше нуля.");
        }

        if (options.SendTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(options.SendTimeout), "Таймаут записи должен быть больше нуля.");
        }

        _options = options;
        _log = log;
        _trustedProxies = options.ProxyProtocol.Enabled
            ? options.ProxyProtocol.TrustedProxies.Select(TrustedProxyNetwork.Parse).ToArray()
            : [];
    }

    /// <summary>Адрес, к которому привязан сервер. null, пока сервер не запущен.</summary>
    public EndPoint? LocalEndPoint
    {
        get
        {
            lock (_lifecycleGate)
            {
                return _listener?.LocalEndpoint;
            }
        }
    }

    /// <inheritdoc />
    public Task StartAsync(
        Func<ITransportConnection, CancellationToken, Task> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);

        lock (_lifecycleGate)
        {
            if (_acceptLoop is not null)
            {
                throw new InvalidOperationException("Сервер транспорта уже запущен.");
            }

            var listener = new TcpListener(_options.EndPoint);
            listener.Start();
            _listener = listener;

            var stopCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _stopCts = stopCts;
            _acceptLoop = Task.Run(() => AcceptLoopAsync(listener, handler, stopCts.Token));
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Task acceptLoop = Task.CompletedTask;
        CancellationTokenSource? stopCts = null;
        TcpListener? listener = null;

        lock (_lifecycleGate)
        {
            if (_acceptLoop is not null && _stopCts is not null && _listener is not null)
            {
                acceptLoop = _acceptLoop;
                stopCts = _stopCts;
                listener = _listener;
            }

            _acceptLoop = null;
            _stopCts = null;
            _listener = null;
        }

        if (stopCts is null || listener is null)
        {
            return;
        }

        stopCts.Cancel();
        listener.Stop();
        await acceptLoop.WaitAsync(cancellationToken);
        stopCts.Dispose();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await StopAsync(CancellationToken.None);

    private async Task AcceptLoopAsync(
        TcpListener listener,
        Func<ITransportConnection, CancellationToken, Task> handler,
        CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await listener.AcceptTcpClientAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (SocketException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex) when (ex is SocketException or IOException or ObjectDisposedException)
                {
                    // Например, исчерпались дескрипторы: пауза, чтобы не крутиться вхолостую.
                    Report("ошибка приёма соединения", ex);
                    await Task.Delay(AcceptRetryDelayMilliseconds, cancellationToken);
                    continue;
                }

                _ = HandleConnectionAsync(client, handler, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Сервер останавливается: приём заканчивается.
        }
        finally
        {
            listener.Stop();
        }
    }

    // Проводит одно соединение: рукопожатие, затем обработчик ядра, пока соединение живо.
    private async Task HandleConnectionAsync(
        TcpClient client,
        Func<ITransportConnection, CancellationToken, Task> handler,
        CancellationToken cancellationToken)
    {
        var upgraded = false;
        try
        {
            using var handshakeTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            handshakeTimeout.CancelAfter(_options.HandshakeTimeout);

            var transport = await TryUpgradeAsync(client, handshakeTimeout.Token);
            if (transport is null)
            {
                return;
            }

            upgraded = true;
            await handler(transport, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Сервер останавливается.
        }
        catch (Exception ex)
        {
            // До передачи ядру сбой относится к рукопожатию, после неё к обработке соединения.
            Report(upgraded ? "ошибка обработки соединения" : "рукопожатие WebSocket не завершено", ex);
        }
        finally
        {
            client.Dispose();
        }
    }

    // PROXY-заголовок, TLS и HTTP-рукопожатие. null, если соединение отклонено.
    private async Task<WebSocketTransportConnection?> TryUpgradeAsync(
        TcpClient client,
        CancellationToken cancellationToken)
    {
        Stream stream = client.GetStream();
        var remoteEndPoint = client.Client.RemoteEndPoint;

        if (_options.ProxyProtocol.Enabled)
        {
            var proxy = await ProxyProtocolReader.ReadAsync(stream, remoteEndPoint, _trustedProxies, cancellationToken);
            if (proxy.Rejected)
            {
                _log.Write(
                    ProtocolLogLevel.Warning,
                    "PROXY-заголовок прислал недоверенный отправитель: соединение закрыто.");
                return null;
            }

            stream = proxy.Stream;
            remoteEndPoint = proxy.ClientEndPoint ?? remoteEndPoint;
        }

        var secure = await TlsServerStreamFactory.AuthenticateAsync(stream, _options.Certificate, cancellationToken);
        var requestHead = await WebSocketHandshake.TryReadRequestHeadAsync(secure, cancellationToken);
        if (requestHead is null)
        {
            _log.Write(ProtocolLogLevel.Warning, "Заголовок HTTP-запроса не прочитан: соединение закрыто.");
            return null;
        }

        if (!WebSocketHandshake.IsUpgradeRequest(requestHead))
        {
            await secure.WriteAsync(WebSocketHandshake.BuildFailureResponse(404, "Not Found"), cancellationToken);
            return null;
        }

        if (!WebSocketHandshake.TryGetAcceptKey(requestHead, out var acceptKey))
        {
            await secure.WriteAsync(WebSocketHandshake.BuildFailureResponse(400, "Bad Request"), cancellationToken);
            return null;
        }

        await secure.WriteAsync(WebSocketHandshake.BuildSwitchingProtocolsResponse(acceptKey), cancellationToken);
        return new WebSocketTransportConnection(secure, client, remoteEndPoint, _options.SendTimeout);
    }

    private void Report(string message, Exception exception) =>
        _log.Write(ProtocolLogLevel.Warning, $"{message} ({exception.GetType().Name}).");
}
