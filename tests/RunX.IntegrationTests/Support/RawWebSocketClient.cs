using System.Buffers.Binary;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using RunX.Protocol.Adapters;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Собственный клиент WebSocket без библиотеки: сам проводит TCP, TLS и рукопожатие,
/// поэтому умеет присылать нестандартный ключ, подпротокол и PROXY-заголовок.
/// </summary>
internal sealed class RawWebSocketClient : IDisposable
{
    private static readonly byte[] Mask = [0x11, 0x22, 0x33, 0x44];

    private static readonly byte[] CloseNormal = [0x03, 0xE8];

    private readonly TcpClient _client;
    private readonly SslStream _stream;

    private RawWebSocketClient(TcpClient client, SslStream stream)
    {
        _client = client;
        _stream = stream;
    }

    /// <summary>Статусная строка ответа рукопожатия.</summary>
    public string StatusLine { get; private set; } = string.Empty;

    /// <summary>Заголовки ответа рукопожатия: имя в исходном регистре и значение.</summary>
    public IReadOnlyDictionary<string, string> ResponseHeaders { get; private set; } = new Dictionary<string, string>();

    /// <summary>Код последнего полученного кадра закрытия. null, если кадра закрытия не было.</summary>
    public ushort? CloseCode { get; private set; }

    /// <summary>Защищённый поток соединения.</summary>
    public Stream Stream => _stream;

    /// <summary>Открывает TCP, при необходимости пишет PROXY-заголовок и проводит TLS, без рукопожатия WebSocket.</summary>
    public static async Task<RawWebSocketClient> OpenAsync(
        IPEndPoint endPoint,
        X509Certificate2 certificate,
        string? proxyHeader = null,
        CancellationToken cancellationToken = default)
    {
        var (client, stream) = await OpenTlsAsync(endPoint, certificate, proxyHeader, cancellationToken);
        return new RawWebSocketClient(client, stream);
    }

    /// <summary>Открывает соединение и проводит рукопожатие WebSocket с заданным ключом.</summary>
    public static async Task<RawWebSocketClient> ConnectAsync(
        IPEndPoint endPoint,
        X509Certificate2 certificate,
        string key,
        string? subprotocol = null,
        string? proxyHeader = null,
        CancellationToken cancellationToken = default)
    {
        var socket = await OpenAsync(endPoint, certificate, proxyHeader, cancellationToken);
        try
        {
            var protocol = subprotocol is null ? string.Empty : $"Sec-WebSocket-Protocol: {subprotocol}\r\n";
            await socket.ExchangeAsync(BuildRequest(key, protocol), cancellationToken);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>Открывает TCP, при необходимости пишет PROXY-заголовок и проводит TLS.</summary>
    public static async Task<(TcpClient Client, SslStream Stream)> OpenTlsAsync(
        IPEndPoint endPoint,
        X509Certificate2 certificate,
        string? proxyHeader,
        CancellationToken cancellationToken)
    {
        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(endPoint, cancellationToken);
            var network = client.GetStream();
            if (proxyHeader is not null)
            {
                await network.WriteAsync(Encoding.ASCII.GetBytes(proxyHeader), cancellationToken);
            }

            var ssl = new SslStream(network, leaveInnerStreamOpen: false);
            await ssl.AuthenticateAsClientAsync(
                new SslClientAuthenticationOptions
                {
                    TargetHost = "runx-test",

                    // Сертификат самоподписанный: доверяем только ему по отпечатку.
                    RemoteCertificateValidationCallback = (_, received, _, _) =>
                        received is not null && received.GetCertHashString() == certificate.Thumbprint,
                },
                cancellationToken);
            return (client, ssl);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Отправляет HTTP-запрос, читает ответ до пустой строки и разбирает статусную строку и заголовки.
    /// </summary>
    public async Task<string> ExchangeAsync(string request, CancellationToken cancellationToken)
    {
        await _stream.WriteAsync(Encoding.ASCII.GetBytes(request), cancellationToken);
        var head = await ReadHeadAsync(_stream, cancellationToken);
        var headers = new Dictionary<string, string>();
        foreach (var line in head.Split("\r\n").Skip(1))
        {
            var colon = line.IndexOf(':');
            if (colon > 0)
            {
                headers[line[..colon].Trim()] = line[(colon + 1)..].Trim();
            }
        }

        StatusLine = head.Split("\r\n")[0];
        ResponseHeaders = headers;
        return head;
    }

    /// <summary>Собирает стандартный запрос рукопожатия с заданным ключом.</summary>
    public static string BuildRequest(string key, string extraHeaders) =>
        "GET / HTTP/1.1\r\nHost: runx-test\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
        + $"Sec-WebSocket-Version: 13\r\nSec-WebSocket-Key: {key}\r\n{extraHeaders}\r\n";

    /// <summary>Отправляет двоичное сообщение одним маскированным кадром.</summary>
    public async Task SendBinaryAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default) =>
        await SendFrameAsync(WebSocketFrame.BinaryOpcode, payload, endOfMessage: true, mask: true, cancellationToken);

    /// <summary>Отправляет кадр с заданными параметрами.</summary>
    public async Task SendFrameAsync(
        byte opcode,
        ReadOnlyMemory<byte> payload,
        bool endOfMessage = true,
        bool mask = true,
        CancellationToken cancellationToken = default)
    {
        var frame = new byte[WebSocketFrame.MaxHeaderSize + Mask.Length + payload.Length];
        var headerSize = WebSocketFrame.WriteHeader(frame, opcode, payload.Length);
        frame[0] = (byte)((endOfMessage ? 0x80 : 0) | opcode);
        var offset = headerSize;

        if (mask)
        {
            frame[1] |= 0x80;
            Mask.CopyTo(frame, offset);
            offset += Mask.Length;
            for (var index = 0; index < payload.Length; index++)
            {
                frame[offset + index] = (byte)(payload.Span[index] ^ Mask[index & 3]);
            }
        }
        else
        {
            payload.Span.CopyTo(frame.AsSpan(offset));
        }

        await _stream.WriteAsync(frame.AsMemory(0, offset + payload.Length), cancellationToken);
    }

    /// <summary>
    /// Читает один кадр сервера и возвращает код операции с полезной нагрузкой.
    /// Кадры PING, PONG и закрытия возвращаются как есть, без обработки.
    /// </summary>
    public async Task<(byte Opcode, byte[] Payload)> ReceiveAsync(CancellationToken cancellationToken = default)
    {
        var header = new byte[WebSocketFrame.MaxHeaderSize];
        await _stream.ReadExactlyAsync(header.AsMemory(0, 2), cancellationToken);
        var opcode = (byte)(header[0] & 0x0F);
        var lengthCode = (int)(header[1] & 0x7F);
        long length = lengthCode;
        switch (lengthCode)
        {
            case WebSocketFrame.MediumLengthCode:
                await _stream.ReadExactlyAsync(header.AsMemory(2, 2), cancellationToken);
                length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(2, 2));
                break;

            case WebSocketFrame.LongLengthCode:
                await _stream.ReadExactlyAsync(header.AsMemory(2, 8), cancellationToken);
                length = (long)BinaryPrimitives.ReadUInt64BigEndian(header.AsSpan(2, 8));
                break;
        }

        // RFC 6455: кадры сервера не маскируются.
        Assert.False((header[1] & 0x80) != 0);

        var payload = new byte[length];
        if (length > 0)
        {
            await _stream.ReadExactlyAsync(payload, cancellationToken);
        }

        if (opcode == WebSocketFrame.CloseOpcode)
        {
            CloseCode = payload.Length >= sizeof(ushort)
                ? BinaryPrimitives.ReadUInt16BigEndian(payload)
                : null;
        }

        return (opcode, payload);
    }

    /// <summary>Читает один кадр сервера, ограничив ожидание по времени.</summary>
    public async Task<(byte Opcode, byte[] Payload)> ReceiveAsync(TimeSpan timeout)
    {
        using var limited = new CancellationTokenSource(timeout);
        return await ReceiveAsync(limited.Token);
    }

    /// <summary>Отправляет кадр закрытия с кодом 1000.</summary>
    public Task SendCloseAsync(CancellationToken cancellationToken = default) =>
        SendFrameAsync(WebSocketFrame.CloseOpcode, CloseNormal, cancellationToken: cancellationToken);

    /// <inheritdoc />
    public void Dispose() => _client.Dispose();

    // Читает заголовок HTTP-ответа до пустой строки или до закрытия соединения.
    private static async Task<string> ReadHeadAsync(Stream stream, CancellationToken cancellationToken)
    {
        var bytes = new List<byte>();
        var one = new byte[1];
        while (true)
        {
            var read = await stream.ReadAsync(one, cancellationToken);
            if (read == 0)
            {
                break;
            }

            bytes.Add(one[0]);
            if (bytes.Count >= 4 && bytes[^4] == '\r' && bytes[^3] == '\n' && bytes[^2] == '\r' && bytes[^1] == '\n')
            {
                break;
            }
        }

        return Encoding.ASCII.GetString(bytes.ToArray());
    }
}
