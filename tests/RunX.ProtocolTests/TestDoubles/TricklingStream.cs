using System.Text;

namespace RunX.ProtocolTests.TestDoubles;

/// <summary>
/// Поток-заглушка, который отдаёт за одно чтение ровно один байт: имитирует медленную
/// доставку запроса по частям.
/// </summary>
internal sealed class TricklingStream(byte[] data) : MemoryStream(data)
{
    /// <inheritdoc />
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        base.ReadAsync(buffer[..1], cancellationToken);
}
