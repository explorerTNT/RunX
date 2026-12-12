using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Обработчик нестандартного типа пакета, который отвечает подтверждением на каждый пакет
/// с флагом <see cref="PrudpFlags.NeedAck"/> и больше ничего не делает.
/// </summary>
/// <remarks>
/// Нужен для служебных пакетов клиента, которые надо подтверждать, иначе клиент считает
/// соединение потерянным. Пакет без флага подтверждения игнорируется.
/// </remarks>
public sealed class AcknowledgingPacketHandler : ICustomPacketHandler
{
    /// <inheritdoc />
    public Task HandleAsync(NexConnection connection, PrudpPacket packet, CancellationToken cancellationToken) =>
        packet.HasFlag(PrudpFlags.NeedAck)
            ? connection.SendAckAsync(packet, cancellationToken)
            : Task.CompletedTask;
}
