using System.Collections.Concurrent;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestDoubles;

/// <summary>
/// Обработчик нестандартного типа пакета-заглушка: запоминает пакеты и ведёт себя так,
/// как задано делегатом. Без делегата ничего не отвечает.
/// </summary>
internal sealed class RecordingPacketHandler : ICustomPacketHandler
{
    private readonly ConcurrentQueue<(NexConnection Connection, PrudpPacket Packet)> _packets = new();

    /// <summary>Пакеты, дошедшие до обработчика, в порядке поступления.</summary>
    public IReadOnlyList<(NexConnection Connection, PrudpPacket Packet)> Packets => _packets.ToArray();

    /// <summary>Поведение: делегат отвечает на пакет или бросает исключение.</summary>
    public Func<NexConnection, PrudpPacket, CancellationToken, Task>? Behavior { get; set; }

    /// <inheritdoc />
    public async Task HandleAsync(NexConnection connection, PrudpPacket packet, CancellationToken cancellationToken)
    {
        _packets.Enqueue((connection, packet));
        if (Behavior is not null)
        {
            await Behavior(connection, packet, cancellationToken);
        }
    }
}
