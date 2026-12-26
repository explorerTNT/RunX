using System.Net.WebSockets;
using RunX.IntegrationTests.Support;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests;

/// <summary>
/// Проверки транспорта WebSocket поверх TLS с настоящими сокетами: рукопожатие, в том
/// числе с нестандартным ключом, кадры и таймаут рукопожатия.
/// </summary>
public class WebSocketTransportTests
{
    private const string StandardKey = "dGhlIHNhbXBsZSBub25jZQ==";

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Handshake_WithStandardKey_Returns101WithExpectedAccept()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        using var socket = await harness.ConnectWebSocketAsync(StandardKey);

        Assert.StartsWith("HTTP/1.1 101", socket.StatusLine, StringComparison.Ordinal);
        Assert.Equal("websocket", socket.ResponseHeaders["Upgrade"]);
        Assert.Equal("Upgrade", socket.ResponseHeaders["Connection"]);
        Assert.Equal("s3pPLMBiTxaQ9kYGzzhZRbK+xOo=", socket.ResponseHeaders["Sec-WebSocket-Accept"]);
        Assert.False(socket.ResponseHeaders.ContainsKey("Sec-WebSocket-Protocol"));
    }

    [Fact]
    public async Task Handshake_WithNonStandardKeyAndProtocol_IsAccepted()
    {
        // Клиент NEX предлагает нестандартный ключ и подпротокол, которые строгие проверители отклоняют.
        const string key = "NEX nonstandard key";
        await using var harness = await IntegrationHarness.StartAsync();

        using var socket = await harness.ConnectWebSocketAsync(key, subprotocol: "NEX");

        Assert.StartsWith("HTTP/1.1 101", socket.StatusLine, StringComparison.Ordinal);
        Assert.Equal(WebSocketHandshake.ComputeAcceptKey(key), socket.ResponseHeaders["Sec-WebSocket-Accept"]);
        Assert.False(socket.ResponseHeaders.ContainsKey("Sec-WebSocket-Protocol"));
    }

    [Fact]
    public async Task Handshake_WithClientWebSocket_StandardClientExchangesPackets()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        using var client = new ClientWebSocket();
        client.Options.RemoteCertificateValidationCallback = (_, _, _, _) => true;
        using var timeout = new CancellationTokenSource(Wait);
        await client.ConnectAsync(new Uri($"wss://{harness.EndPoint}/"), timeout.Token);

        // Соединение ещё не установлено: сервер отвечает только на PING.
        await client.SendAsync(
            harness.Services.PacketEncoder.Encode(TestPackets.Ping(7)),
            WebSocketMessageType.Binary,
            endOfMessage: true,
            timeout.Token);
        var buffer = new byte[1024];
        var received = await client.ReceiveAsync(buffer, timeout.Token);

        Assert.Equal(WebSocketMessageType.Binary, received.MessageType);
        Assert.True(received.EndOfMessage);
        var ack = Assert.Single(harness.Services.PacketDecoder.DecodePackets(buffer[..received.Count]).Packets);
        Assert.Equal(PrudpPacketType.Ping, ack.Type);
        Assert.Equal(PrudpFlags.Ack, ack.Flags);
        Assert.Equal(7, ack.PacketId);
    }

    [Fact]
    public async Task PlainHttpRequest_IsAnsweredWith404()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        using var socket = await RawWebSocketClient.OpenAsync(harness.EndPoint, harness.Certificate);

        var response = await socket.ExchangeAsync("GET /health HTTP/1.1\r\nHost: runx-test\r\n\r\n", CancellationToken.None);

        Assert.StartsWith("HTTP/1.1 404", response, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Handshake_WithoutVersion_IsAnsweredWith400()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        using var socket = await RawWebSocketClient.OpenAsync(harness.EndPoint, harness.Certificate);
        var request = "GET / HTTP/1.1\r\nHost: runx-test\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
            + $"Sec-WebSocket-Key: {StandardKey}\r\n\r\n";

        var response = await socket.ExchangeAsync(request, CancellationToken.None);

        Assert.StartsWith("HTTP/1.1 400", response, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Handshake_ThatNeverCompletes_IsClosedByTimeout()
    {
        // Запас больше минимального: под нагрузкой (все тестовые проекты сразу) рукопожатие TLS само
        // длится дольше 300 мс, и соединение закрывалось ещё до начала запроса.
        await using var harness = await IntegrationHarness.StartAsync(handshakeTimeout: TimeSpan.FromSeconds(2));
        using var socket = await RawWebSocketClient.OpenAsync(harness.EndPoint, harness.Certificate);

        // Запрос начат, но не закончен: пустой строки нет.
        await socket.Stream.WriteAsync("GET / HTTP/1.1\r\nHost: runx-test\r\n"u8.ToArray(), CancellationToken.None);
        using var timeout = new CancellationTokenSource(Wait);
        var read = await ReadToCloseAsync(socket.Stream, timeout.Token);

        Assert.Equal(0, read);
        Assert.Contains(harness.Log.Entries, entry => entry.Level == ProtocolLogLevel.Warning);
    }

    [Fact]
    public async Task UnmaskedFrame_ClosesConnectionWithProtocolError()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        using var socket = await harness.ConnectWebSocketAsync(StandardKey);

        await socket.SendFrameAsync(WebSocketFrame.BinaryOpcode, new byte[] { 1 }, mask: false);
        var (opcode, payload) = await socket.ReceiveAsync(CancellationToken.None);

        Assert.Equal(WebSocketFrame.CloseOpcode, opcode);
        Assert.Equal(new byte[] { 0x03, 0xEA }, payload);
    }

    [Fact]
    public async Task Ping_IsAnsweredWithPong()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        using var socket = await harness.ConnectWebSocketAsync(StandardKey);

        await socket.SendFrameAsync(WebSocketFrame.PingOpcode, new byte[] { 0xAB });
        var (opcode, payload) = await socket.ReceiveAsync(CancellationToken.None);

        Assert.Equal(WebSocketFrame.PongOpcode, opcode);
        Assert.Equal(new byte[] { 0xAB }, payload);
    }

    [Fact]
    public async Task TextMessage_IsIgnoredAndBinaryIsDelivered()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        using var socket = await harness.ConnectWebSocketAsync(StandardKey);

        await socket.SendFrameAsync(WebSocketFrame.TextOpcode, "hello"u8.ToArray());
        await socket.SendBinaryAsync(harness.Services.PacketEncoder.Encode(TestPackets.Ping(3)));
        var (opcode, payload) = await socket.ReceiveAsync(CancellationToken.None);

        Assert.Equal(WebSocketFrame.BinaryOpcode, opcode);
        var ack = Assert.Single(harness.Services.PacketDecoder.DecodePackets(payload).Packets);
        Assert.Equal(PrudpPacketType.Ping, ack.Type);
        Assert.Equal(3, ack.PacketId);
    }

    [Fact]
    public async Task FragmentedMessage_IsDeliveredToCoreWhole()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        using var socket = await harness.ConnectWebSocketAsync(StandardKey);
        var ping = harness.Services.PacketEncoder.Encode(TestPackets.Ping(9));

        await socket.SendFrameAsync(WebSocketFrame.BinaryOpcode, ping.AsMemory(0, 4), endOfMessage: false);
        await socket.SendFrameAsync(WebSocketFrame.ContinuationOpcode, ping.AsMemory(4, 5), endOfMessage: false);
        await socket.SendFrameAsync(WebSocketFrame.ContinuationOpcode, ping.AsMemory(9), endOfMessage: true);
        var (opcode, payload) = await socket.ReceiveAsync(CancellationToken.None);

        Assert.Equal(WebSocketFrame.BinaryOpcode, opcode);
        var ack = Assert.Single(harness.Services.PacketDecoder.DecodePackets(payload).Packets);
        Assert.Equal(PrudpPacketType.Ping, ack.Type);
        Assert.Equal(PrudpFlags.Ack, ack.Flags);
        Assert.Equal(9, ack.PacketId);
    }

    [Fact]
    public async Task MessageWithSixteenBitLength_IsReadFully()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        using var socket = await harness.ConnectWebSocketAsync(StandardKey);
        var pings = Enumerable.Range(1, 200)
            .Select(id => harness.Services.PacketEncoder.Encode(TestPackets.Ping((ushort)id)))
            .ToArray();
        var buffer = pings.SelectMany(ping => ping).ToArray();
        Assert.True(buffer.Length > WebSocketFrame.ShortPayloadLimit);

        await socket.SendBinaryAsync(buffer);

        var acknowledged = new List<ushort>();
        while (acknowledged.Count < pings.Length)
        {
            var (opcode, payload) = await socket.ReceiveAsync(CancellationToken.None);
            Assert.Equal(WebSocketFrame.BinaryOpcode, opcode);
            var ack = Assert.Single(harness.Services.PacketDecoder.DecodePackets(payload).Packets);
            acknowledged.Add(ack.PacketId);
        }

        Assert.Equal(Enumerable.Range(1, 200).Select(id => (ushort)id), acknowledged);
    }

    [Fact]
    public async Task CloseFrame_IsAnsweredWithSameCode()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        using var socket = await harness.ConnectWebSocketAsync(StandardKey);

        await socket.SendCloseAsync();
        var (opcode, payload) = await socket.ReceiveAsync(CancellationToken.None);

        Assert.Equal(WebSocketFrame.CloseOpcode, opcode);
        Assert.Equal(new byte[] { 0x03, 0xE8 }, payload);
    }

    // Читает из потока до закрытия сервером: обрыв соединения считается закрытием.
    private static async Task<int> ReadToCloseAsync(Stream stream, CancellationToken cancellationToken)
    {
        try
        {
            return await stream.ReadAsync(new byte[16], cancellationToken);
        }
        catch (IOException)
        {
            return 0;
        }
    }
}
