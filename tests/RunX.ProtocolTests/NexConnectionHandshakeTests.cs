using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки рукопожатия на соединении: SYN, CONNECT, повторы пакетов и отказы.
/// </summary>
public class NexConnectionHandshakeTests
{
    private static readonly byte[] Ticket = "ticket"u8.ToArray();

    private static readonly byte[] TicketResponse = [4, 0, 0, 0, 5, 0, 0, 0];

    [Fact]
    public async Task Syn_AnswersWithSynAckMirroringClientPorts()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenAsync();

        await harness.SendAsync(PrudpTestData.Syn());

        var synAck = Assert.Single(harness.Sent);
        Assert.Equal(PrudpPacketType.Syn, synAck.Type);
        Assert.Equal(PrudpFlags.Ack | PrudpFlags.HasSize, synAck.Flags);
        Assert.Equal(PrudpTestData.ServerType, synAck.SourceType);
        Assert.Equal(PrudpTestData.ServerPort, synAck.SourcePort);
        Assert.Equal(PrudpTestData.ClientType, synAck.DestType);
        Assert.Equal(PrudpTestData.ClientPort, synAck.DestPort);
        Assert.Equal(16, synAck.ConnectionSignature!.Length);
        Assert.Equal(NexConnectionState.Handshaking, connection.State);
    }

    [Fact]
    public async Task RepeatedSyn_ReturnsSameSignature()
    {
        await using var harness = new ConnectionHarness();
        await harness.OpenAsync();
        await harness.SendAsync(PrudpTestData.Syn());

        await harness.SendAsync(PrudpTestData.Syn());

        var first = harness.Sent[0];
        var second = harness.Sent[1];
        Assert.Equal(PrudpPacketType.Syn, second.Type);
        Assert.Equal(first.ConnectionSignature, second.ConnectionSignature);
    }

    [Fact]
    public async Task Syn_AfterConnect_IsAnsweredWithoutStateChange()
    {
        await using var harness = new ConnectionHarness();
        var connects = 0;
        harness.Server.OnConnect = _ => connects++;
        var connection = await harness.OpenConnectedAsync();

        await harness.SendAsync(PrudpTestData.Syn());

        Assert.Equal(PrudpPacketType.Syn, harness.LastSent().Type);
        Assert.Equal(NexConnectionState.Connected, connection.State);
        Assert.Equal(1, connects);
    }

    [Fact]
    public async Task Connect_WithoutSyn_IsIgnored()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenAsync();

        await harness.SendAsync(PrudpTestData.Connect(TestSupport.AccessKey, null, Ticket));

        Assert.Empty(harness.Sent);
        Assert.Empty(harness.TicketPayloads);
        Assert.Equal(NexConnectionState.Handshaking, connection.State);
    }

    [Fact]
    public async Task Connect_WithWrongAccessKey_IsRejected()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenAsync();
        await harness.SendAsync(PrudpTestData.Syn());
        var synAck = harness.LastSent();

        await harness.SendAsync(PrudpTestData.Connect(TestSupport.OtherAccessKey, synAck.ConnectionSignature, Ticket));

        Assert.Single(harness.Sent);
        Assert.Empty(harness.TicketPayloads);
        Assert.Equal(NexConnectionState.Handshaking, connection.State);
    }

    [Fact]
    public async Task Connect_WithoutSignature_IsRejected()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenAsync();
        await harness.SendAsync(PrudpTestData.Syn());
        var connect = PrudpTestData.Connect(TestSupport.AccessKey, harness.LastSent().ConnectionSignature, Ticket);
        connect.Signature = null;

        await harness.SendAsync(connect);

        Assert.Single(harness.Sent);
        Assert.Equal(NexConnectionState.Handshaking, connection.State);
    }

    [Fact]
    public async Task Connect_WithValidTicket_CompletesHandshake()
    {
        await using var harness = new ConnectionHarness();
        harness.OnTicket(_ => new ValueTask<TicketValidationResult>(TicketValidationResult.Accept(TicketResponse)));
        var connects = 0;
        harness.Server.OnConnect = _ => connects++;
        var connection = await harness.OpenAsync();

        await harness.ConnectAsync(connection, Ticket);

        var connectAck = harness.LastSent();
        Assert.Equal(PrudpPacketType.Connect, connectAck.Type);
        Assert.Equal(PrudpFlags.Ack | PrudpFlags.HasSize, connectAck.Flags);
        Assert.Equal(1, connectAck.PacketId);
        Assert.Equal(TicketResponse, connectAck.Payload);
        Assert.Equal(NexConnectionState.Connected, connection.State);
        Assert.Equal(Ticket, Assert.Single(harness.TicketPayloads));
        Assert.Equal(1, connects);
        Assert.Equal(1, harness.Server.ConnectionCount);
    }

    [Fact]
    public async Task RepeatedConnect_ReplaysSameAckWithoutSecondHook()
    {
        await using var harness = new ConnectionHarness();
        harness.OnTicket(_ => new ValueTask<TicketValidationResult>(TicketValidationResult.Accept(TicketResponse)));
        var connects = 0;
        harness.Server.OnConnect = _ => connects++;
        var connection = await harness.OpenConnectedAsync(Ticket);
        var firstAck = harness.LastSent();

        await harness.ConnectAsync(connection, Ticket);

        var secondAck = harness.LastSent();
        Assert.Equal(PrudpPacketType.Connect, secondAck.Type);
        Assert.Equal(TicketResponse, secondAck.Payload);
        Assert.Equal(firstAck.Payload, secondAck.Payload);
        Assert.Equal(1, connects);
        Assert.Single(harness.TicketPayloads);
    }

    [Fact]
    public async Task Connect_WhenTicketRejected_StaysHandshaking()
    {
        await using var harness = new ConnectionHarness();
        harness.OnTicket(_ => new ValueTask<TicketValidationResult>(TicketValidationResult.Reject()));
        var connection = await harness.OpenAsync();

        await harness.ConnectAsync(connection, Ticket);

        Assert.Single(harness.Sent);
        Assert.Equal(NexConnectionState.Handshaking, connection.State);
    }

    [Fact]
    public async Task Connect_WhenTicketValidatorThrows_StaysHandshaking()
    {
        await using var harness = new ConnectionHarness();
        harness.OnTicket(_ => throw new InvalidOperationException("сбой проверки билета"));
        var connection = await harness.OpenAsync();

        await harness.ConnectAsync(connection, Ticket);

        Assert.Single(harness.Sent);
        Assert.Equal(NexConnectionState.Handshaking, connection.State);
    }

    [Fact]
    public async Task Connect_WhenOnConnectHookThrows_ConnectionStaysConnected()
    {
        await using var harness = new ConnectionHarness();
        harness.Server.OnConnect = _ => throw new InvalidOperationException("сбой хука");
        var connection = await harness.OpenAsync();

        await harness.ConnectAsync(connection);

        Assert.Equal(NexConnectionState.Connected, connection.State);
        Assert.Equal(PrudpPacketType.Connect, harness.LastSent().Type);
    }
}
