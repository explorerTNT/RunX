using System.Security.Cryptography;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Случайная подпись соединения: 16 случайных байт на соединение. Клиент лишь возвращает
/// подпись обратно в CONNECT, поэтому подходит любое значение, лишь бы сервер помнил
/// то, которое выдал на SYN.
/// </summary>
public sealed class RandomConnectionSignatureProvider : IConnectionSignatureProvider
{
    private const int SignatureLength = 16;

    /// <inheritdoc />
    public byte[] CreateSignature() => RandomNumberGenerator.GetBytes(SignatureLength);
}
