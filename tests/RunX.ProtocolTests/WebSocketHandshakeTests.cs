using System.Text;
using RunX.Protocol.Adapters;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки рукопожатия WebSocket: чтение запроса, послабления нестандартному клиенту NEX
/// и отказы запросам, с которыми обмен невозможен.
/// </summary>
public class WebSocketHandshakeTests
{
    private const string StandardKey = "dGhlIHNhbXBsZSBub25jZQ==";

    private const string StandardRequest =
        "GET / HTTP/1.1\r\nHost: server.example\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
        + "Sec-WebSocket-Version: 13\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n";

    [Fact]
    public async Task TryReadRequestHeadAsync_ReadsHeadBeforeEmptyLine()
    {
        using var stream = new MemoryStream(Encoding.ASCII.GetBytes(StandardRequest + "rest"));

        var head = await WebSocketHandshake.TryReadRequestHeadAsync(stream, CancellationToken.None);

        Assert.Equal(StandardRequest, head);
        Assert.Equal("rest", ReadRemaining(stream));
    }

    // Читает из потока всё, что осталось после заголовка.
    private static string ReadRemaining(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        return reader.ReadToEnd();
    }

    [Fact]
    public async Task TryReadRequestHeadAsync_AcceptsHeadArrivingByteByByte()
    {
        using var stream = new TricklingStream(Encoding.ASCII.GetBytes(StandardRequest));

        var head = await WebSocketHandshake.TryReadRequestHeadAsync(stream, CancellationToken.None);

        Assert.Equal(StandardRequest, head);
    }

    [Fact]
    public async Task TryReadRequestHeadAsync_TooLargeHead_ReturnsNull()
    {
        using var stream = new MemoryStream(new byte[WebSocketHandshake.MaxRequestHeadSize + 1]);

        Assert.Null(await WebSocketHandshake.TryReadRequestHeadAsync(stream, CancellationToken.None));
    }

    [Fact]
    public async Task TryReadRequestHeadAsync_ClosedBeforeEmptyLine_ReturnsNull()
    {
        using var stream = new MemoryStream("GET / HTTP/1.1\r\nHost: server.example\r\n"u8.ToArray());

        Assert.Null(await WebSocketHandshake.TryReadRequestHeadAsync(stream, CancellationToken.None));
    }

    [Fact]
    public void TryGetAcceptKey_MatchesRfcExample()
    {
        var accepted = WebSocketHandshake.TryGetAcceptKey(StandardRequest, out var acceptKey);

        Assert.True(accepted);
        Assert.Equal("s3pPLMBiTxaQ9kYGzzhZRbK+xOo=", acceptKey);
    }

    [Fact]
    public void TryGetAcceptKey_AcceptsNonStandardKeyAndProtocol()
    {
        // Клиент NEX предлагает нестандартный ключ и подпротокол: строгий проверитель такой запрос отвергает.
        var request = StandardRequest
            .Replace(StandardKey, "NEX nonstandard key")
            .Replace("Upgrade: websocket\r\n", "Upgrade: websocket\r\nSec-WebSocket-Protocol: NEX\r\n");

        var accepted = WebSocketHandshake.TryGetAcceptKey(request, out var acceptKey);

        Assert.True(accepted);
        Assert.Equal(WebSocketHandshake.ComputeAcceptKey("NEX nonstandard key"), acceptKey);
    }

    [Fact]
    public void TryGetAcceptKey_IgnoresHeaderCase()
    {
        var request = "get / HTTP/1.1\r\nhost: x\r\nUPGRADE: WEBSOCKET\r\nconnection: keep-alive, Upgrade\r\n"
            + "sec-websocket-version: 13\r\nSEC-WEBSOCKET-KEY: abc\r\n\r\n";

        Assert.True(WebSocketHandshake.TryGetAcceptKey(request, out var acceptKey));
        Assert.Equal(WebSocketHandshake.ComputeAcceptKey("abc"), acceptKey);
    }

    [Fact]
    public void TryGetAcceptKey_RejectsRequestsWithoutWhichExchangeIsImpossible()
    {
        string[] invalid =
        [
            StandardRequest.Replace(StandardKey, ""),
            StandardRequest.Replace("Sec-WebSocket-Key:", "X-Key:"),
            StandardRequest.Replace("Sec-WebSocket-Version: 13", "Sec-WebSocket-Version: 12"),
            StandardRequest.Replace("Sec-WebSocket-Version: 13\r\n", ""),
            StandardRequest.Replace("Connection: Upgrade", "Connection: keep-alive"),
            StandardRequest.Replace("Connection: Upgrade\r\n", ""),
            StandardRequest.Replace("Upgrade: websocket", "Upgrade: other"),
            StandardRequest.Replace("Upgrade: websocket\r\n", ""),
            StandardRequest.Replace("GET", "POST"),
        ];

        Assert.All(invalid, request => Assert.False(WebSocketHandshake.TryGetAcceptKey(request, out _)));
    }

    [Fact]
    public void IsUpgradeRequest_RequiresUpgradeHeaderOrKey()
    {
        Assert.True(WebSocketHandshake.IsUpgradeRequest(StandardRequest));
        Assert.True(WebSocketHandshake.IsUpgradeRequest(StandardRequest.Replace("Upgrade: websocket\r\n", "")));
        Assert.False(WebSocketHandshake.IsUpgradeRequest("GET / HTTP/1.1\r\nHost: x\r\n\r\n"));
    }

    [Fact]
    public void BuildSwitchingProtocolsResponse_AcceptsWithoutSubprotocol()
    {
        var response = Encoding.ASCII.GetString(WebSocketHandshake.BuildSwitchingProtocolsResponse("abc"));

        Assert.StartsWith("HTTP/1.1 101 Switching Protocols\r\n", response, StringComparison.Ordinal);
        Assert.Contains("Upgrade: websocket\r\n", response, StringComparison.Ordinal);
        Assert.Contains("Connection: Upgrade\r\n", response, StringComparison.Ordinal);
        Assert.Contains("Sec-WebSocket-Accept: abc\r\n\r\n", response, StringComparison.Ordinal);
        Assert.DoesNotContain("Sec-WebSocket-Protocol", response, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildFailureResponse_HasCodeAndNoBody()
    {
        var response = Encoding.ASCII.GetString(WebSocketHandshake.BuildFailureResponse(404, "Not Found"));

        Assert.Equal("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n", response);
    }
}
