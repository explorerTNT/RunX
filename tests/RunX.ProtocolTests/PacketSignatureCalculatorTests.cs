using System.Security.Cryptography;
using System.Text;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки вычислителя подписи пакета через порт. Подпись = HMAC-MD5(md5(ключ доступа),
/// md5(ключ доступа) || подпись соединения); подписывается только CONNECT с NeedAck.
/// </summary>
public class PacketSignatureCalculatorTests
{
    private const string Key = TestSupport.AccessKey;

    private static PrudpPacket Connect(PrudpFlags flags) => new() { Type = PrudpPacketType.Connect, Flags = flags };

    private static byte[]? Compute(string accessKey, PrudpPacket packet, byte[] connectionSignature) =>
        TestSupport.Services.PacketSignatures.Compute(accessKey, packet, connectionSignature);

    [Fact]
    public void Compute_ForConnectWithNeedAck_MatchesFormula()
    {
        var connectionSignature = PrudpTestData.Repeat(0x5C, 16);

        var signature = Compute(Key, Connect(PrudpFlags.NeedAck), connectionSignature);

        // Ожидание считается независимо по формуле: key = md5(ключ доступа),
        // подпись = HMAC-MD5(key, key || подпись соединения). Слабые алгоритмы применяются
        // только для совместимости с проверяемым протоколом.
#pragma warning disable CA5351
        var key = MD5.HashData(Encoding.UTF8.GetBytes(Key));
        byte[] data = [.. key, .. connectionSignature];

        Assert.Equal(16, signature!.Length);
        Assert.Equal(HMACMD5.HashData(key, data), signature);
#pragma warning restore CA5351
    }

    [Fact]
    public void Compute_IsDeterministic()
    {
        var packet = Connect(PrudpFlags.NeedAck);
        var connectionSignature = PrudpTestData.Repeat(0x5C, 16);

        var first = Compute(Key, packet, connectionSignature);
        var second = Compute(Key, packet, connectionSignature);

        Assert.Equal(first, second);
    }

    [Fact]
    public void Compute_DependsOnAccessKey()
    {
        var packet = Connect(PrudpFlags.NeedAck);
        var connectionSignature = PrudpTestData.Repeat(0x5C, 16);

        var first = Compute(Key, packet, connectionSignature);
        var second = Compute(TestSupport.OtherAccessKey, packet, connectionSignature);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Compute_DependsOnConnectionSignature()
    {
        var packet = Connect(PrudpFlags.NeedAck);

        var first = Compute(Key, packet, PrudpTestData.Repeat(0x5C, 16));
        var second = Compute(Key, packet, PrudpTestData.Repeat(0x5D, 16));

        Assert.NotEqual(first, second);
    }

    [Theory]
    [InlineData(PrudpPacketType.Data, PrudpFlags.NeedAck)]
    [InlineData(PrudpPacketType.Syn, PrudpFlags.NeedAck)]
    [InlineData(PrudpPacketType.Connect, PrudpFlags.Reliable)]
    [InlineData(PrudpPacketType.Connect, PrudpFlags.Ack)]
    [InlineData(PrudpPacketType.Disconnect, PrudpFlags.NeedAck)]
    [InlineData(PrudpPacketType.Ping, PrudpFlags.NeedAck)]
    public void Compute_ReturnsNullForUnsignedPackets(PrudpPacketType type, PrudpFlags flags)
    {
        var packet = new PrudpPacket { Type = type, Flags = flags };

        // Подписывается только CONNECT с NeedAck.
        Assert.Null(Compute(Key, packet, PrudpTestData.Repeat(0x5C, 16)));
    }

    [Fact]
    public void Compute_NullArguments_Throw()
    {
        var packet = Connect(PrudpFlags.NeedAck);

        Assert.Throws<ArgumentNullException>(() => Compute(null!, packet, PrudpTestData.Repeat(0x5C, 16)));
        Assert.Throws<ArgumentNullException>(() => Compute(Key, null!, PrudpTestData.Repeat(0x5C, 16)));
    }

    [Fact]
    public void Md5Calculator_DoesNotDependOnPacketAddresses()
    {
        // Подпись зависит только от типа, флагов, ключа доступа и подписи соединения.
        var bare = Connect(PrudpFlags.NeedAck);
        var addressed = Connect(PrudpFlags.NeedAck);
        addressed.SourcePort = 1;
        addressed.DestPort = 2;
        addressed.PacketId = 9;
        var connectionSignature = PrudpTestData.Repeat(0x5C, 16);

        Assert.Equal(Compute(Key, bare, connectionSignature), Compute(Key, addressed, connectionSignature));
    }

    [Fact]
    public void Md5Calculator_CanBeCreatedDirectly()
    {
        // Адаптер подключается снаружи: он создаётся отдельно и реализует порт.
        IPacketSignatureCalculator calculator = new Md5PacketSignatureCalculator();

        Assert.Equal(16, calculator.Compute(Key, Connect(PrudpFlags.NeedAck), PrudpTestData.Repeat(0x5C, 16))!.Length);
    }
}
