using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Порт декодера пакетов: разбирает байты линии в модели пакетов.
/// </summary>
public interface IPacketDecoder
{
    /// <summary>
    /// Разбирает столько полных пакетов, сколько содержит буфер, и возвращает пакеты
    /// вместе с недочитанным хвостом (его нужно дополнить следующими данными).
    /// Неверный байт magic и обрезанная опция считаются грубой ошибкой.
    /// </summary>
    PacketDecodeResult DecodePackets(ReadOnlyMemory<byte> buffer);
}
