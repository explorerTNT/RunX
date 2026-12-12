using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки рукопожатия PRUDP: согласование версии, подпись соединения
/// и проверка подписи клиента в CONNECT.
/// </summary>
public class PrudpHandshakeTests
{
    private static readonly PrudpRoute ExpectedRoute = new(
        PrudpTestData.ServerType,
        PrudpTestData.ServerPort,
        PrudpTestData.ClientType,
        PrudpTestData.ClientPort);

    private static readonly byte[] Response = [4, 0, 0, 0, 5, 0, 0, 0];

    [Fact]
    public void AcceptSyn_AnswersAsPortTheClientTargeted()
    {
        var handshake = new PrudpHandshake();

        handshake.AcceptSyn(PrudpTestData.Syn(), TestSupport.SwitchSettings);

        Assert.Equal(ExpectedRoute, handshake.Route);
    }

    [Fact]
    public void AcceptSyn_AgreesOnLowerMinorVersionAndCommonFunctions()
    {
        var settings = new NexSettings { PrudpMinorVersion = 5, SupportedFunctions = 0xF0 };
        var syn = PrudpTestData.Syn(minorVersion: 7);
        syn.SupportedFunc = 0x3C;
        var higher = new PrudpHandshake();
        var lower = new PrudpHandshake();

        higher.AcceptSyn(syn, settings);
        lower.AcceptSyn(PrudpTestData.Syn(minorVersion: 3), settings);

        Assert.Equal(5, higher.CreateSynAck(Array.Empty<byte>()).MinorVersion);
        Assert.Equal(3, lower.CreateSynAck(Array.Empty<byte>()).MinorVersion);
        Assert.Equal(0x30u, higher.CreateSynAck(Array.Empty<byte>()).SupportedFunc);
    }

    [Fact]
    public void CreateSynAck_CarriesAckHasSizeAndSignature()
    {
        var handshake = Handshake();

        var synAck = handshake.CreateSynAck(new byte[] { 1, 2, 3 });

        Assert.Equal(PrudpPacketType.Syn, synAck.Type);
        Assert.Equal(PrudpFlags.Ack | PrudpFlags.HasSize, synAck.Flags);
        Assert.Equal(new byte[] { 1, 2, 3 }, synAck.ConnectionSignature);
        Assert.Equal(ExpectedRoute.SourceType, synAck.SourceType);
        Assert.Equal(ExpectedRoute.SourcePort, synAck.SourcePort);
        Assert.Equal(ExpectedRoute.DestType, synAck.DestType);
        Assert.Equal(ExpectedRoute.DestPort, synAck.DestPort);
    }

    [Fact]
    public void GetOrCreateSignature_ReturnsSameSignatureOnRepeatedCalls()
    {
        var handshake = Handshake();
        var provider = new CountingSignatureProvider();

        var first = handshake.GetOrCreateSignature(provider);
        var second = handshake.GetOrCreateSignature(provider);

        Assert.Same(first, second);
        Assert.Equal(1, provider.Calls);
    }

    [Fact]
    public void VerifyConnect_ValidSignature_IsTrue()
    {
        var handshake = HandshakeWithSignature(out var signature);

        var verified = handshake.VerifyConnect(
            Connect(TestSupport.AccessKey, signature),
            TestSupport.AccessKey,
            TestSupport.Services.PacketSignatures);

        Assert.True(verified);
    }

    [Fact]
    public void VerifyConnect_WrongAccessKey_IsFalse()
    {
        var handshake = HandshakeWithSignature(out var signature);

        var verified = handshake.VerifyConnect(
            Connect(TestSupport.OtherAccessKey, signature),
            TestSupport.AccessKey,
            TestSupport.Services.PacketSignatures);

        Assert.False(verified);
    }

    [Fact]
    public void VerifyConnect_MissingSignature_IsFalse()
    {
        var handshake = HandshakeWithSignature(out var signature);
        var connect = Connect(TestSupport.AccessKey, signature);
        connect.Signature = null;

        Assert.False(handshake.VerifyConnect(connect, TestSupport.AccessKey, TestSupport.Services.PacketSignatures));
    }

    [Fact]
    public void VerifyConnect_WithoutNeedAck_IsFalse()
    {
        var handshake = HandshakeWithSignature(out var signature);
        var connect = PrudpTestData.Connect(TestSupport.AccessKey, signature, [], PrudpFlags.Reliable);

        Assert.False(handshake.VerifyConnect(connect, TestSupport.AccessKey, TestSupport.Services.PacketSignatures));
    }

    [Fact]
    public void VerifyConnect_BeforeSyn_IsFalse()
    {
        var handshake = new PrudpHandshake();
        var connect = PrudpTestData.Connect(TestSupport.AccessKey, CountingSignatureProvider.Signature, []);

        Assert.False(handshake.VerifyConnect(connect, TestSupport.AccessKey, TestSupport.Services.PacketSignatures));
    }

    [Fact]
    public void CreateConnectAck_CarriesResponseAndReplaysIt()
    {
        var handshake = Handshake();

        var connectAck = handshake.CreateConnectAck(Response);

        Assert.Equal(PrudpPacketType.Connect, connectAck.Type);
        Assert.Equal(PrudpFlags.Ack | PrudpFlags.HasSize, connectAck.Flags);
        Assert.Equal(1, connectAck.PacketId);
        Assert.Equal(Response, connectAck.Payload);
        Assert.Equal(Response, handshake.CreateConnectAck().Payload);
    }

    [Fact]
    public void CreateConnectAck_NewResponseReplacesPrevious()
    {
        var handshake = Handshake();
        handshake.CreateConnectAck(Response);

        Assert.Equal(new byte[] { 9 }, handshake.CreateConnectAck(new byte[] { 9 }).Payload);
    }

    private static PrudpHandshake Handshake()
    {
        var handshake = new PrudpHandshake();
        handshake.AcceptSyn(PrudpTestData.Syn(), TestSupport.SwitchSettings);
        return handshake;
    }

    private static PrudpHandshake HandshakeWithSignature(out byte[] signature)
    {
        var handshake = Handshake();
        signature = handshake.GetOrCreateSignature(new CountingSignatureProvider());
        return handshake;
    }

    private static PrudpPacket Connect(string accessKey, byte[] connectionSignature) =>
        PrudpTestData.Connect(accessKey, connectionSignature, []);
}
