using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestDoubles;

/// <summary>
/// Собственная фабрика потоков-обёртка: создаёт те же потоки, что и внутренняя фабрика,
/// но каждый новый писатель начинает с заданного байта-префикса.
/// Нужна, чтобы проверить, что кодек RMC работает с любой фабрикой потоков через порт.
/// </summary>
internal sealed class PrefixingStreamFactory(IStreamFactory inner, byte prefix) : IStreamFactory
{
    /// <inheritdoc />
    public IStreamWriter CreateWriter(NexSettings settings)
    {
        var writer = inner.CreateWriter(settings);
        writer.WriteU8(prefix);
        return writer;
    }

    /// <inheritdoc />
    public IStreamReader CreateReader(ReadOnlyMemory<byte> data, NexSettings settings) =>
        inner.CreateReader(data, settings);
}
