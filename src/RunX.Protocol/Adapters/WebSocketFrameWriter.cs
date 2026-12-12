using System.Net.Sockets;
using System.Security.Authentication;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Запись кадров WebSocket в поток: по одному кадру за раз и с таймаутом записи.
/// </summary>
/// <remarks>Кадры разных задач не перемешиваются: запись каждого кадра идёт под семафором.</remarks>
public sealed class WebSocketFrameWriter
{
    private readonly Stream _stream;
    private readonly TimeSpan _sendTimeout;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly byte[] _header = new byte[WebSocketFrame.MaxHeaderSize];

    /// <summary>Создаёт писателя над защищённым потоком.</summary>
    public WebSocketFrameWriter(Stream stream, TimeSpan sendTimeout)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _stream = stream;
        _sendTimeout = sendTimeout;
    }

    /// <summary>
    /// Пишет кадр, дождавшись своей очереди. Сбой транспорта и таймаут записи бросают исключение.
    /// </summary>
    public async Task SendAsync(byte opcode, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await WriteAsync(opcode, payload, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Пишет кадр, не ожидая очереди записи: для кадра закрытия, когда ждать нельзя.
    /// Возвращает false, если идёт другая запись или кадр написать не удалось.
    /// </summary>
    public async Task<bool> TrySendWithoutWaitingAsync(byte opcode, ReadOnlyMemory<byte> payload)
    {
        if (!await _gate.WaitAsync(TimeSpan.Zero))
        {
            return false;
        }

        try
        {
            await WriteAsync(opcode, payload, CancellationToken.None);
            return true;
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Проверяет, означает ли исключение обрыв или закрытие транспорта.</summary>
    public static bool IsTransportFailure(Exception exception) =>
        exception is IOException or SocketException or ObjectDisposedException or AuthenticationException
            or OperationCanceledException;

    private async Task WriteAsync(byte opcode, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_sendTimeout);

        var headerSize = WebSocketFrame.WriteHeader(_header, opcode, payload.Length);
        await _stream.WriteAsync(_header.AsMemory(0, headerSize), timeout.Token);
        await _stream.WriteAsync(payload, timeout.Token);
        await _stream.FlushAsync(timeout.Token);
    }
}
