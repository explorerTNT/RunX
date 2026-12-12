namespace RunX.Protocol.Domain;

/// <summary>
/// Приём данных соединения: отбрасывание повторов и сборка входящих сообщений из фрагментов.
/// </summary>
/// <remarks>
/// Номера надёжных пакетов заворачиваются, поэтому повтор распознаётся по окну последних
/// обработанных сообщений, а не по сравнению чисел. Не потокобезопасен: используется
/// только потоком приёма соединения.
/// </remarks>
public sealed class InboundDataChannel
{
    private readonly ReceiveSequenceWindow _window = new();
    private readonly FragmentAssembler _assembler = new();

    /// <summary>
    /// Принимает пакет DATA без флагов подтверждения и возвращает статус вместе с полным
    /// сообщением, если оно собралось.
    /// </summary>
    public (FragmentStatus Status, ReadOnlyMemory<byte> Message) Accept(PrudpPacket packet, int maxMessageSize)
    {
        var reliable = packet.HasFlag(PrudpFlags.Reliable);

        // Повтор последнего фрагмента уже обработанного сообщения не должен попасть в сборщик.
        if (reliable && packet.FragmentId == FragmentAssembler.LastFragment && _window.Contains(packet.PacketId))
        {
            return (FragmentStatus.Ignored, default);
        }

        var (status, message) = _assembler.Append(packet, maxMessageSize);

        // Сообщение, повторённое клиентом целиком, соберётся снова, но в обработку не уйдёт.
        if (status == FragmentStatus.Complete && reliable && !_window.TryMark(packet.PacketId))
        {
            return (FragmentStatus.Ignored, default);
        }

        return (status, message);
    }

    /// <summary>Сбрасывает начатую сборку.</summary>
    public void Reset() => _assembler.Reset();
}
