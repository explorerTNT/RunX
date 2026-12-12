using System.Net;
using System.Text;
using RunX.Protocol.Adapters;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки чтения заголовка PROXY-протокола: разбор адреса клиента, доверие отправителю
/// и сохранность байтов, когда заголовка нет.
/// </summary>
public class ProxyProtocolReaderTests
{
    private static readonly byte[] Header = "PROXY TCP4 203.0.113.7 198.51.100.1 4242 443\r\n"u8.ToArray();

    private static readonly EndPoint Peer = new IPEndPoint(IPAddress.Loopback, 5000);

    private static readonly TrustedProxyNetwork[] LoopbackTrusted = [TrustedProxyNetwork.Parse("127.0.0.0/8")];

    [Fact]
    public void ParseClientEndPoint_ReadsTcp4AddressAndPort()
    {
        var endPoint = ProxyProtocolReader.ParseClientEndPoint("TCP4 203.0.113.7 198.51.100.1 4242 443");

        Assert.Equal(new IPEndPoint(IPAddress.Parse("203.0.113.7"), 4242), endPoint);
    }

    [Fact]
    public void ParseClientEndPoint_ReadsTcp6AddressAndPort()
    {
        var endPoint = ProxyProtocolReader.ParseClientEndPoint("TCP6 2001:db8::7 2001:db8::1 4242 443");

        Assert.Equal(new IPEndPoint(IPAddress.Parse("2001:db8::7"), 4242), endPoint);
    }

    [Theory]
    [InlineData("UNKNOWN anything")]
    [InlineData("TCP4")]
    [InlineData("TCP4 not-an-address 198.51.100.1 4242 443")]
    [InlineData("TCP4 203.0.113.7 198.51.100.1 not-a-port 443")]
    [InlineData("TCP4 203.0.113.7 198.51.100.1 70000 443")]
    [InlineData("TCP4 203.0.113.7 198.51.100.1 -1 443")]
    public void ParseClientEndPoint_MalformedLine_ReturnsNull(string line)
    {
        Assert.Null(ProxyProtocolReader.ParseClientEndPoint(line));
    }

    [Fact]
    public async Task ReadAsync_HeaderFromTrustedProxy_ReturnsClientEndPoint()
    {
        using var stream = new MemoryStream([.. Header, .. "rest"u8.ToArray()]);

        var result = await ProxyProtocolReader.ReadAsync(stream, Peer, LoopbackTrusted, CancellationToken.None);

        Assert.Equal(new IPEndPoint(IPAddress.Parse("203.0.113.7"), 4242), result.ClientEndPoint);
        Assert.False(result.Rejected);

        // Заголовок изъят, остальное осталось в потоке.
        Assert.Equal("rest", ReadRemaining(result.Stream));
    }

    [Fact]
    public async Task ReadAsync_HeaderFromUntrustedPeer_IsRejected()
    {
        using var stream = new MemoryStream(Header);
        var trusted = new[] { TrustedProxyNetwork.Parse("192.0.2.1") };

        var result = await ProxyProtocolReader.ReadAsync(
            stream, new IPEndPoint(IPAddress.Parse("10.1.2.3"), 5), trusted, CancellationToken.None);

        Assert.True(result.Rejected);
        Assert.Null(result.ClientEndPoint);
    }

    [Fact]
    public async Task ReadAsync_NoHeader_LeavesAllBytesInStream()
    {
        using var stream = new MemoryStream("ABCDEF"u8.ToArray());

        var result = await ProxyProtocolReader.ReadAsync(stream, Peer, LoopbackTrusted, CancellationToken.None);

        Assert.Null(result.ClientEndPoint);
        Assert.False(result.Rejected);
        Assert.Equal("ABCDEF", ReadRemaining(result.Stream));
    }

    [Fact]
    public async Task ReadAsync_NoHeader_FeedsPrefixAndRestPieceByPiece()
    {
        using var stream = new MemoryStream("ABCDEF"u8.ToArray());
        var result = await ProxyProtocolReader.ReadAsync(stream, Peer, LoopbackTrusted, CancellationToken.None);
        using var reader = new BinaryReader(result.Stream, Encoding.ASCII, leaveOpen: true);

        Assert.Equal("AB", new string(reader.ReadChars(2)));
        Assert.Equal("CDE", new string(reader.ReadChars(3)));
        Assert.Equal("F", new string(reader.ReadChars(1)));
    }

    [Fact]
    public async Task ReadAsync_UnknownForm_KeepsPeerAddress()
    {
        using var stream = new MemoryStream("PROXY UNKNOWN anything\r\n"u8.ToArray());

        var result = await ProxyProtocolReader.ReadAsync(stream, Peer, LoopbackTrusted, CancellationToken.None);

        Assert.Null(result.ClientEndPoint);
        Assert.False(result.Rejected);
    }

    [Fact]
    public async Task ReadAsync_LineTooLong_IsNotTrustedAsAddress()
    {
        var header = "PROXY " + new string('x', ProxyProtocolReader.MaxHeaderLength) + "\r\n";
        using var stream = new MemoryStream(Encoding.ASCII.GetBytes(header));

        var result = await ProxyProtocolReader.ReadAsync(stream, Peer, LoopbackTrusted, CancellationToken.None);

        Assert.Null(result.ClientEndPoint);
        Assert.False(result.Rejected);
    }

    // Читает из потока всё, что осталось после заголовка.
    private static string ReadRemaining(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        return reader.ReadToEnd();
    }
}
