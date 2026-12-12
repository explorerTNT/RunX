using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestDoubles;

/// <summary>
/// Детерминированный источник случайных байт: выдаёт байты подряд с заданного значения,
/// поэтому тест заранее знает, какие ключи будут выпущены. Не потокобезопасен: тесты
/// вызывают его по очереди.
/// </summary>
internal sealed class SequentialRandom(byte first = 0x40) : ISecureRandom
{
    private byte _next = first;

    /// <summary>Число вызовов.</summary>
    public int Calls { get; private set; }

    /// <summary>Запрошенные размеры в порядке вызовов.</summary>
    public List<int> RequestedSizes { get; } = [];

    /// <inheritdoc />
    public byte[] GetBytes(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

        Calls++;
        RequestedSizes.Add(count);

        var bytes = new byte[count];
        for (var index = 0; index < count; index++)
        {
            bytes[index] = unchecked(_next++);
        }

        return bytes;
    }
}
