using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Порт кодировщика пакетов: превращает модель пакета в байты линии.
/// </summary>
public interface IPacketEncoder
{
    /// <summary>Сериализует пакет.</summary>
    byte[] Encode(PrudpPacket packet);
}
