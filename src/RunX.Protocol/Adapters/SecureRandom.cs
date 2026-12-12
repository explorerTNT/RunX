using System.Security.Cryptography;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Случайные байты из системного криптографически стойкого генератора. Используется для ключей
/// сессий и ключей билетов.
/// </summary>
public sealed class SecureRandom : ISecureRandom
{
    /// <inheritdoc />
    public byte[] GetBytes(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        return RandomNumberGenerator.GetBytes(count);
    }
}
