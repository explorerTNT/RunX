using System.Security.Cryptography;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Adapters;

/// <summary>HMAC-SHA256 из библиотеки платформы. Сравнение подписей за постоянное время.</summary>
public sealed class SystemConsoleHmac : IConsoleHmac
{
    /// <inheritdoc />
    public byte[] Sha256(ReadOnlyMemory<byte> key, ReadOnlySpan<byte> data)
    {
        return HMACSHA256.HashData(key.Span, data);
    }

    /// <inheritdoc />
    public bool Verify(ReadOnlyMemory<byte> key, ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature)
    {
        var expected = Sha256(key, data);
        return signature.Length == expected.Length && CryptographicOperations.FixedTimeEquals(expected, signature);
    }
}
