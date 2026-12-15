using System.Buffers.Binary;
using System.Security.Cryptography;
using RunX.Identity.Ports;

namespace RunX.Identity.Adapters;

/// <summary>
/// Случайные числа и байты из системного криптографически стойкого генератора.
/// Используется для идентификаторов аккаунтов и сессий, солей и секретов токенов.
/// </summary>
public sealed class RandomSecretGenerator : ISecretGenerator
{
    /// <inheritdoc />
    public ulong NextUInt64()
    {
        Span<byte> bytes = stackalloc byte[8];
        ulong value;
        do
        {
            RandomNumberGenerator.Fill(bytes);
            value = BinaryPrimitives.ReadUInt64LittleEndian(bytes);
        }
        while (value == 0);
        return value;
    }

    /// <inheritdoc />
    public byte[] NextBytes(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        return RandomNumberGenerator.GetBytes(length);
    }
}
