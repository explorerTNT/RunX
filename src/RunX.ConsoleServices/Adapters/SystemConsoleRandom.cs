using System.Security.Cryptography;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Случайные байты из системного криптографически стойкого генератора. Используется для
/// вызовов dauth и идентификаторов токенов.
/// </summary>
public sealed class SystemConsoleRandom : IConsoleRandom
{
    /// <inheritdoc />
    public byte[] NextBytes(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        return RandomNumberGenerator.GetBytes(count);
    }
}
