using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки значений перечислений настроек: каждое значение кодируется заданным числом.
/// </summary>
public class SettingsKindTests
{
    [Theory]
    [InlineData(TransportKind.Udp, 0)]
    [InlineData(TransportKind.Tcp, 1)]
    [InlineData(TransportKind.WebSocket, 2)]
    public void TransportKind_HasWireValues(TransportKind kind, int expected)
    {
        Assert.Equal(expected, (int)kind);
    }

    [Theory]
    [InlineData(CompressionKind.None, 0)]
    [InlineData(CompressionKind.Zlib, 1)]
    public void CompressionKind_HasWireValues(CompressionKind kind, int expected)
    {
        Assert.Equal(expected, (int)kind);
    }

    [Theory]
    [InlineData(EncryptionKind.None, 0)]
    [InlineData(EncryptionKind.Rc4, 1)]
    public void EncryptionKind_HasWireValues(EncryptionKind kind, int expected)
    {
        Assert.Equal(expected, (int)kind);
    }

    [Theory]
    [InlineData(KeyDerivationKind.Old, 0)]
    [InlineData(KeyDerivationKind.New, 1)]
    public void KeyDerivationKind_HasWireValues(KeyDerivationKind kind, int expected)
    {
        Assert.Equal(expected, (int)kind);
    }
}
