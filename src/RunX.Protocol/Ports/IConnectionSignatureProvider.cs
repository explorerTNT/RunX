namespace RunX.Protocol.Ports;

/// <summary>
/// Порт поставщика подписи соединения. Подпись создаётся для нового соединения и выдаётся
/// клиенту на SYN, а клиент возвращает её обратно в CONNECT.
/// </summary>
public interface IConnectionSignatureProvider
{
    /// <summary>Создаёт подпись соединения для нового соединения.</summary>
    byte[] CreateSignature();
}
