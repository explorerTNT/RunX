using System.Net;
using System.Net.Sockets;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Одно соединение WebSocket поверх TLS: реализует порт транспорта через читателя и писателя
/// кадров. Каждый пакет уходит одним двоичным сообщением.
/// </summary>
public sealed class WebSocketTransportConnection : ITransportConnection
{
    private readonly WebSocketFrameWriter _writer;
    private readonly WebSocketFrameReader _reader;
    private readonly TcpClient _client;
    private int _closed;

    internal WebSocketTransportConnection(
        Stream stream,
        TcpClient client,
        EndPoint? remoteEndPoint,
        TimeSpan sendTimeout)
    {
        _client = client;
        RemoteEndPoint = remoteEndPoint;
        _writer = new WebSocketFrameWriter(stream, sendTimeout);
        _reader = new WebSocketFrameReader(stream, _writer, () => BeginClose(sendCloseFrame: false));
    }

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint { get; }

    /// <inheritdoc />
    public Task<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
        _reader.ReadAsync(buffer, cancellationToken);

    /// <inheritdoc />
    public async Task SendAsync(ReadOnlyMemory<byte> packet, CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _closed) != 0)
        {
            return;
        }

        try
        {
            await _writer.SendAsync(WebSocketFrame.BinaryOpcode, packet, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (WebSocketFrameWriter.IsTransportFailure(ex))
        {
            BeginClose(sendCloseFrame: false);
        }
    }

    /// <inheritdoc />
    public void Close() => BeginClose(sendCloseFrame: true);

    private void BeginClose(bool sendCloseFrame)
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0)
        {
            return;
        }

        _ = CloseTransportAsync(sendCloseFrame);
    }

    // Кадр закрытия отправляется, только если поток свободен для записи: ожидать очередь нельзя.
    private async Task CloseTransportAsync(bool sendCloseFrame)
    {
        try
        {
            if (sendCloseFrame)
            {
                await _writer.TrySendWithoutWaitingAsync(
                    WebSocketFrame.CloseOpcode,
                    WebSocketFrame.CloseNormalPayload.ToArray());
            }
        }
        catch (Exception ex) when (WebSocketFrameWriter.IsTransportFailure(ex))
        {
            // Соединение уже разорвано: остаётся освободить сокет.
        }
        finally
        {
            _client.Dispose();
        }
    }
}
