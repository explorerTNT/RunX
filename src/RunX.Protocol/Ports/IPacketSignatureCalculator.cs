using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Порт вычислителя подписи пакета: проверяет или строит подпись, доказывающую, что
/// отправитель пакета знает ключ доступа.
/// </summary>
public interface IPacketSignatureCalculator
{
    /// <summary>
    /// Возвращает подпись пакета для заданного ключа доступа и подписи соединения
    /// либо null, если такой пакет не подписывается.
    /// </summary>
    byte[]? Compute(string accessKey, PrudpPacket packet, ReadOnlyMemory<byte> connectionSignature);
}
