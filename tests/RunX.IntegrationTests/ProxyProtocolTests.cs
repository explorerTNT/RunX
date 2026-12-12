using System.Net;
using System.Security.Authentication;
using RunX.IntegrationTests.Support;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests;

/// <summary>
/// Проверки PROXY-протокола на настоящих сокетах: заголовок принимается только от доверенного
/// прокси, адрес клиента восстанавливается, а по умолчанию разбор выключен.
/// </summary>
public class ProxyProtocolTests
{
    private const string Header = "PROXY TCP4 203.0.113.7 198.51.100.1 4242 443\r\n";

    private const string StandardKey = "dGhlIHNhbXBsZSBub25jZQ==";

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Disabled_HeaderIsNotParsedAndTlsFails()
    {
        using var certificate = TestCertificates.Create();
        var (transport, endPoint, accepted) = await CaptureTransport.StartAsync(certificate, new ProxyProtocolOptions());
        await using var owned = transport;

        var failure = await Assert.ThrowsAnyAsync<Exception>(
            () => RawWebSocketClient.OpenTlsAsync(endPoint, certificate, Header, CancellationToken.None));

        // Выключенный разбор не отличает заголовок от TLS: handshake срывается.
        Assert.True(failure is AuthenticationException or IOException, $"Неожиданный тип исключения: {failure.GetType().Name}.");
        await Task.Delay(200);
        Assert.False(accepted.Connection.IsCompleted);
    }

    [Fact]
    public async Task Enabled_HeaderFromTrustedProxy_RestoresClientAddress()
    {
        using var certificate = TestCertificates.Create();
        var (transport, endPoint, accepted) = await CaptureTransport.StartAsync(
            certificate,
            new ProxyProtocolOptions { Enabled = true, TrustedProxies = ["127.0.0.1"] });
        await using var owned = transport;
        using var socket = await RawWebSocketClient.ConnectAsync(
            endPoint, certificate, StandardKey, proxyHeader: Header);

        var connection = await accepted.Connection.WaitAsync(Wait);

        Assert.Equal(new IPEndPoint(IPAddress.Parse("203.0.113.7"), 4242), connection.RemoteEndPoint);

        // После заголовка обмен данными идёт как обычно.
        var codec = new PrudpLiteCodec();
        await socket.SendBinaryAsync(codec.Encode(TestPackets.Ping(5)));
        var buffer = new byte[1024];
        var read = await connection.ReceiveAsync(buffer, CancellationToken.None);
        var ping = Assert.Single(codec.DecodePackets(buffer[..read]).Packets);
        Assert.Equal(PrudpPacketType.Ping, ping.Type);

        await connection.SendAsync(codec.Encode(TestPackets.Ping(ping.PacketId, PrudpFlags.Ack)), CancellationToken.None);
        var (opcode, payload) = await socket.ReceiveAsync(Wait);
        Assert.Equal(WebSocketFrame.BinaryOpcode, opcode);
        var ack = Assert.Single(codec.DecodePackets(payload).Packets);
        Assert.Equal(PrudpFlags.Ack, ack.Flags);
        accepted.Release();
    }

    [Fact]
    public async Task Enabled_HeaderFromUntrustedPeer_IsRejected()
    {
        using var certificate = TestCertificates.Create();
        var (transport, endPoint, accepted) = await CaptureTransport.StartAsync(
            certificate,
            new ProxyProtocolOptions { Enabled = true, TrustedProxies = ["192.0.2.1"] });
        await using var owned = transport;

        var failure = await Assert.ThrowsAnyAsync<Exception>(
            () => RawWebSocketClient.OpenTlsAsync(endPoint, certificate, Header, CancellationToken.None));

        // Недоверенный отправитель получает закрытие до TLS.
        Assert.True(failure is AuthenticationException or IOException, $"Неожиданный тип исключения: {failure.GetType().Name}.");
        await Task.Delay(200);
        Assert.False(accepted.Connection.IsCompleted);
    }

    [Fact]
    public async Task Enabled_ConnectionWithoutHeaderFromTrustedRange_Works()
    {
        using var certificate = TestCertificates.Create();
        var (transport, endPoint, accepted) = await CaptureTransport.StartAsync(
            certificate,
            new ProxyProtocolOptions { Enabled = true, TrustedProxies = ["127.0.0.0/8"] });
        await using var owned = transport;

        using var socket = await RawWebSocketClient.ConnectAsync(endPoint, certificate, StandardKey);

        var connection = await accepted.Connection.WaitAsync(Wait);

        var remote = Assert.IsType<IPEndPoint>(connection.RemoteEndPoint);
        Assert.Equal(IPAddress.Loopback, remote.Address);
        accepted.Release();
    }
}
