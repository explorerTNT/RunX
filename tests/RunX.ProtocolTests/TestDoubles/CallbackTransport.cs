using System.Net;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestDoubles;

/// <summary>
/// Транспорт-заглушка, который при отправке пакета вызывает заданный делегат и запоминает
/// пакет. Нужен, чтобы подтвердить пакет прямо в момент отправки.
/// </summary>
internal sealed class CallbackTransport(Action onSend) : ITransportConnection
{
    private readonly List<byte[]> _sent = [];

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => null;

    /// <summary>Отправленные пакеты в порядке отправки.</summary>
    public IReadOnlyList<byte[]> Sent => _sent;

    /// <inheritdoc />
    public Task<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken) => Task.FromResult(0);

    /// <inheritdoc />
    public Task SendAsync(ReadOnlyMemory<byte> packet, CancellationToken cancellationToken)
    {
        _sent.Add(packet.ToArray());
        onSend();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Close()
    {
        // Транспорт в памяти не держит ресурсов.
    }
}
