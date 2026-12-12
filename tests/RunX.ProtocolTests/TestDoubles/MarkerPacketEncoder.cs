using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestDoubles;

/// <summary>
/// Собственный кодировщик пакетов-заглушка: вместо пакета пишет постоянный маркер.
/// Нужен, чтобы проверить заменяемость адаптера через порт.
/// </summary>
internal sealed class MarkerPacketEncoder : IPacketEncoder
{
    /// <summary>Маркер, который заглушка возвращает вместо закодированного пакета.</summary>
    public static byte[] Marker { get; } = [0xC0, 0xFE];

    /// <inheritdoc />
    public byte[] Encode(PrudpPacket packet) => Marker;
}
