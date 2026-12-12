using RunX.Protocol;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки нестандартных типов пакетов: пакет типа вне SYN, CONNECT, DATA, PING и DISCONNECT
/// передаётся зарегистрированному обработчику, который сам решает, подтверждать ли его.
/// </summary>
public class CustomPacketHandlerTests
{
    private static PrudpPacket CustomPacket(byte type = 8, PrudpFlags flags = PrudpFlags.NeedAck) => new()
    {
        Type = (PrudpPacketType)type,
        Flags = flags,
        SourceType = PrudpTestData.ClientType,
        SourcePort = PrudpTestData.ClientPort,
        DestType = PrudpTestData.ServerType,
        DestPort = PrudpTestData.ServerPort,
        FragmentId = 3,
        PacketId = 0x0304,
        Payload = [0xAA, 0xBB],
    };

    [Theory]
    [InlineData((byte)5)]
    [InlineData((byte)8)]
    [InlineData((byte)15)]
    public async Task AcknowledgingHandler_AcksCustomPacketWithSameTypeFragmentAndNumber(byte type)
    {
        await using var harness = new ConnectionHarness();
        await harness.OpenConnectedAsync();
        harness.Server.RegisterCustomPacketHandler(type, new AcknowledgingPacketHandler());

        await harness.SendAsync(CustomPacket(type));

        // SYN+ACK и CONNECT+ACK уже отправлены, третий пакет это подтверждение.
        var ack = harness.LastSent();
        Assert.Equal((PrudpPacketType)type, ack.Type);
        Assert.Equal(PrudpFlags.Ack, ack.Flags);
        Assert.Equal(3, ack.FragmentId);
        Assert.Equal(0x0304, ack.PacketId);
        Assert.Equal(3, harness.Sent.Count);
    }

    [Fact]
    public async Task Handler_ReceivesConnectionAndPacket()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        var handler = new RecordingPacketHandler();
        harness.Server.RegisterCustomPacketHandler(8, handler);

        await harness.SendAsync(CustomPacket());

        var received = Assert.Single(handler.Packets);
        Assert.Same(connection, received.Connection);
        Assert.Equal((PrudpPacketType)8, received.Packet.Type);
        Assert.Equal(PrudpFlags.NeedAck, received.Packet.Flags);
        Assert.Equal(0x0304, received.Packet.PacketId);
        Assert.Equal(new byte[] { 0xAA, 0xBB }, received.Packet.Payload);

        // Обработчик сам решает, что отвечать: без его ответа ничего не отправляется.
        Assert.Equal(2, harness.Sent.Count);
    }

    [Fact]
    public async Task AcknowledgingHandler_WithoutNeedAck_SendsNothing()
    {
        await using var harness = new ConnectionHarness();
        await harness.OpenConnectedAsync();
        harness.Server.RegisterCustomPacketHandler(8, new AcknowledgingPacketHandler());

        await harness.SendAsync(CustomPacket(flags: PrudpFlags.None));

        Assert.Equal(2, harness.Sent.Count);
    }

    [Fact]
    public async Task Handler_IsCalledBeforeHandshake()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenAsync();
        var handler = new RecordingPacketHandler();
        harness.Server.RegisterCustomPacketHandler(8, handler);

        await harness.SendAsync(CustomPacket());

        Assert.Same(connection, Assert.Single(handler.Packets).Connection);
        Assert.Equal(NexConnectionState.Handshaking, connection.State);
    }

    [Fact]
    public async Task Register_ReplacesPreviousHandler()
    {
        await using var harness = new ConnectionHarness();
        await harness.OpenConnectedAsync();
        var first = new RecordingPacketHandler();
        var second = new RecordingPacketHandler();
        harness.Server.RegisterCustomPacketHandler(8, first);
        harness.Server.RegisterCustomPacketHandler(8, second);

        await harness.SendAsync(CustomPacket());

        Assert.Empty(first.Packets);
        Assert.Single(second.Packets);
    }

    [Fact]
    public async Task HandlerThrows_ConnectionStaysAliveAndWarningIsLogged()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();
        harness.Server.RegisterCustomPacketHandler(
            8,
            new RecordingPacketHandler { Behavior = (_, _, _) => throw new InvalidOperationException("SECRET-PACKET-DATA") });

        await harness.SendAsync(CustomPacket());

        Assert.Equal(NexConnectionState.Connected, connection.State);
        Assert.Contains("обработчик пакета типа 8", harness.Log.Text, StringComparison.Ordinal);
        Assert.Contains("InvalidOperationException", harness.Log.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-PACKET-DATA", harness.Log.Text, StringComparison.Ordinal);

        // Соединение продолжает обрабатывать обычные пакеты.
        await harness.SendAsync(PrudpTestData.Ping(0x0506));
        Assert.Equal(PrudpPacketType.Ping, harness.LastSent().Type);
    }

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)1)]
    [InlineData((byte)2)]
    [InlineData((byte)3)]
    [InlineData((byte)4)]
    public void Register_TypeHandledByCore_Throws(byte type)
    {
        var server = ProtocolModule.CreateServer(
            TestSupport.Services, new NexServerOptions(), new FakeTicketValidator(), new NullProtocolLog(), new ManualClock());

        Assert.Throws<ArgumentException>(() => server.RegisterCustomPacketHandler(type, new AcknowledgingPacketHandler()));
    }

    [Fact]
    public async Task Register_Null_Throws()
    {
        await using var harness = new ConnectionHarness();

        Assert.Throws<ArgumentNullException>(() => harness.Server.RegisterCustomPacketHandler(8, null!));
    }

    [Fact]
    public async Task Factory_CreatesAcknowledgingHandler()
    {
        await using var harness = new ConnectionHarness();
        await harness.OpenConnectedAsync();
        ICustomPacketHandler handler = ProtocolModule.CreateAcknowledgingPacketHandler();

        harness.Server.RegisterCustomPacketHandler(8, handler);
        await harness.SendAsync(CustomPacket());

        Assert.Equal(PrudpFlags.Ack, harness.LastSent().Flags);
    }
}
