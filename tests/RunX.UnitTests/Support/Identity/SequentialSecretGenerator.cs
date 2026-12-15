using RunX.Identity.Ports;

namespace RunX.UnitTests.Support.Identity;

/// <summary>
/// Детерминированный источник случайности: 64-битные числа идут подряд от единицы,
/// байты каждого запроса вычисляются из отдельного счётчика. Тесты заранее знают,
/// какие идентификаторы будут выданы.
/// </summary>
internal sealed class SequentialSecretGenerator : ISecretGenerator
{
    private ulong _nextNumber = 1;
    private ulong _nextBytes = 1;

    /// <summary>Размеры запрошенных массивов байтов в порядке запросов.</summary>
    public List<int> ByteRequestSizes { get; } = [];

    /// <summary>Следующее 64-битное число, которое вернёт генератор.</summary>
    public ulong NextNumber => _nextNumber;

    /// <inheritdoc />
    public ulong NextUInt64() => _nextNumber++;

    /// <inheritdoc />
    public byte[] NextBytes(int length)
    {
        ByteRequestSizes.Add(length);
        var seed = _nextBytes++;
        var bytes = new byte[length];
        for (var index = 0; index < length; index++)
        {
            bytes[index] = (byte)(seed * 31 + (ulong)index * 7);
        }

        return bytes;
    }
}
