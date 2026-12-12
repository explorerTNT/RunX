using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Результат разбора буфера пакетов.
/// </summary>
public sealed class PacketDecodeResult
{
    /// <summary>
    /// Создаёт результат разбора.
    /// </summary>
    public PacketDecodeResult(IReadOnlyList<PrudpPacket> packets, ReadOnlyMemory<byte> remainder, Exception? error)
    {
        Packets = packets;
        Remainder = remainder;
        Error = error;
    }

    /// <summary>Пакеты, разобранные до конца буфера или до ошибки.</summary>
    public IReadOnlyList<PrudpPacket> Packets { get; }

    /// <summary>
    /// Недочитанный хвост: начало неполного пакета, которое нужно дополнить следующими данными.
    /// При ошибке сюда входит и пакет с ошибкой.
    /// </summary>
    public ReadOnlyMemory<byte> Remainder { get; }

    /// <summary>Ошибка разбора или null, если её не было.</summary>
    public Exception? Error { get; }
}
