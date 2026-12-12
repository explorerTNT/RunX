using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Реестр обработчиков нестандартных типов пакетов. Типы от SYN до PING обрабатывает само
/// ядро, поэтому регистрация для них отвергается: такой обработчик никогда бы не вызвался.
/// </summary>
/// <remarks>Регистрация и поиск безопасны из разных потоков.</remarks>
internal sealed class CustomPacketRegistry
{
    private readonly ConcurrentDictionary<byte, ICustomPacketHandler> _handlers = new();

    /// <summary>Регистрирует обработчик типа пакета, заменяя прежний.</summary>
    /// <exception cref="ArgumentException">Тип пакета обрабатывается ядром.</exception>
    public void Register(byte packetType, ICustomPacketHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);

        if (packetType <= (byte)PrudpPacketType.Ping)
        {
            throw new ArgumentException(
                $"Тип пакета {packetType} обрабатывается ядром, пользовательский обработчик для него не вызывается.",
                nameof(packetType));
        }

        _handlers[packetType] = handler;
    }

    /// <summary>Ищет обработчик по номеру типа пакета.</summary>
    public bool TryGet(byte packetType, [NotNullWhen(true)] out ICustomPacketHandler? handler) =>
        _handlers.TryGetValue(packetType, out handler);
}
