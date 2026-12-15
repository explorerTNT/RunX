using RunX.ConsoleServices.Ports;

namespace RunX.UnitTests.Support.ConsoleServices;

/// <summary>
/// Детерминированный источник случайности: байты каждого запроса вычисляются из номера
/// запроса, поэтому тесты заранее знают, что будет выдано. Запоминает размеры запросов.
/// </summary>
internal sealed class SequentialConsoleRandom : IConsoleRandom
{
    private ulong _next = 1;

    /// <summary>Размеры запрошенных массивов в порядке запросов.</summary>
    public List<int> RequestedSizes { get; } = [];

    /// <inheritdoc />
    public byte[] NextBytes(int count)
    {
        RequestedSizes.Add(count);
        var bytes = new byte[count];
        for (var index = 0; index < count; index++)
        {
            bytes[index] = (byte)(_next * 31 + (ulong)index * 7);
        }

        _next++;
        return bytes;
    }
}
