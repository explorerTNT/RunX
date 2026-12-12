using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Порт кодировщика сообщений RMC.
/// </summary>
public interface IRmcEncoder
{
    /// <summary>Сериализует сообщение вместе с префиксом длины u32.</summary>
    byte[] Encode(RmcMessage message);
}
