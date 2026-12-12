using System.Net;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestDoubles;

/// <summary>
/// Транспорт-заглушка: отдаёт соединению порции байтов по очереди и запоминает отправленные
/// пакеты. Порция считается обработанной, когда соединение снова спрашивает данные.
/// </summary>
internal sealed class FakeTransportConnection : ITransportConnection
{
    private readonly object _gate = new();
    private readonly Queue<(byte[] Bytes, TaskCompletionSource Processed)> _incoming = new();
    private readonly List<byte[]> _sent = [];
    private readonly TaskCompletionSource _dataAvailable = CreateSignal();
    private TaskCompletionSource? _delivered;
    private int _headOffset;
    private int _closeCount;
    private bool _closed;

    /// <summary>Адрес удалённой стороны, который сообщает транспорт. По умолчанию неизвестен.</summary>
    public EndPoint? Address { get; set; }

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => Address;

    /// <summary>Пакеты, отправленные соединением до закрытия транспорта, в порядке отправки.</summary>
    public IReadOnlyList<byte[]> Sent
    {
        get
        {
            lock (_gate)
            {
                return _sent.ToArray();
            }
        }
    }

    /// <summary>Число фактических закрытий транспорта.</summary>
    public int CloseCount
    {
        get
        {
            lock (_gate)
            {
                return _closeCount;
            }
        }
    }

    /// <summary>
    /// Передаёт порцию байтов соединению и ждёт, пока оно её не обработает или не закроется.
    /// </summary>
    public async Task DeliverAsync(byte[] chunk, Task connectionCompletion)
    {
        var processed = CreateSignal();
        lock (_gate)
        {
            _incoming.Enqueue((chunk, processed));
            _dataAvailable.TrySetResult();
        }

        await await Task.WhenAny(processed.Task, connectionCompletion);
    }

    /// <summary>Передаёт порцию, не дожидаясь обработки: для сценариев с блокирующим обработчиком.</summary>
    public void Post(byte[] chunk)
    {
        lock (_gate)
        {
            _incoming.Enqueue((chunk, CreateSignal()));
            _dataAvailable.TrySetResult();
        }
    }

    /// <inheritdoc />
    public async Task<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        while (true)
        {
            Task wait;
            int count;

            lock (_gate)
            {
                // Соединение вернулось за данными: предыдущая порция обработана полностью.
                _delivered?.TrySetResult();
                _delivered = null;

                if (_incoming.TryPeek(out var head))
                {
                    count = Math.Min(buffer.Length, head.Bytes.Length - _headOffset);
                    head.Bytes.AsMemory(_headOffset, count).CopyTo(buffer);
                    _headOffset += count;
                    if (_headOffset == head.Bytes.Length)
                    {
                        _incoming.Dequeue();
                        _headOffset = 0;
                        _delivered = head.Processed;
                    }

                    return count;
                }

                if (_closed)
                {
                    return 0;
                }

                wait = _dataAvailable.Task;
            }

            await wait;
        }
    }

    /// <inheritdoc />
    public Task SendAsync(ReadOnlyMemory<byte> packet, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            // Как настоящий транспорт, заглушка не отправляет ничего после закрытия.
            if (!_closed)
            {
                _sent.Add(packet.ToArray());
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Close()
    {
        lock (_gate)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            _closeCount++;
            _dataAvailable.TrySetResult();
        }
    }

    private static TaskCompletionSource CreateSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
