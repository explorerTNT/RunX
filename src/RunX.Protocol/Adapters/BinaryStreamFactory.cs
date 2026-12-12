using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Двоичная фабрика потоков: создаёт двоичные читатель и писатель NEX.
/// </summary>
public sealed class BinaryStreamFactory : IStreamFactory
{
    /// <inheritdoc />
    public IStreamWriter CreateWriter(NexSettings settings) => new BinaryStreamWriter(settings);

    /// <inheritdoc />
    public IStreamReader CreateReader(ReadOnlyMemory<byte> data, NexSettings settings) =>
        new BinaryStreamReader(data, settings);
}
