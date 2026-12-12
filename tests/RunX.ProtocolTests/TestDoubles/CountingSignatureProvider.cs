using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestDoubles;

/// <summary>
/// Поставщик подписи соединения-заглушка: каждый раз возвращает одну и ту же подпись
/// и считает вызовы.
/// </summary>
internal sealed class CountingSignatureProvider : IConnectionSignatureProvider
{
    private int _calls;

    /// <summary>Подпись, которую возвращает поставщик.</summary>
    public static byte[] Signature { get; } = [0xAB, 0xCD, 0xEF, 0x01];

    /// <summary>Число вызовов.</summary>
    public int Calls => _calls;

    /// <inheritdoc />
    public byte[] CreateSignature()
    {
        Interlocked.Increment(ref _calls);
        return Signature;
    }
}
