using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Порт обработчика нестандартного типа пакета PRUDP, то есть типа вне SYN, CONNECT, DATA,
/// PING и DISCONNECT. Обработчик регистрируется на сервере по номеру типа.
/// </summary>
/// <remarks>
/// Может вызываться одновременно для разных соединений и в любом состоянии соединения, в том
/// числе до завершения рукопожатия. Подтверждение отправляет сам обработчик, когда пакет
/// пришёл с флагом <see cref="PrudpFlags.NeedAck"/>, через <see cref="NexConnection.SendAckAsync"/>.
/// Исключение обработчика попадает в журнал без данных пакета, соединение продолжает работать.
/// </remarks>
public interface ICustomPacketHandler
{
    /// <summary>Обрабатывает пакет <paramref name="packet"/> соединения <paramref name="connection"/>.</summary>
    Task HandleAsync(NexConnection connection, PrudpPacket packet, CancellationToken cancellationToken);
}
