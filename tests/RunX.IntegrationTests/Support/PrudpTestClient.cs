using System.Net;
using RunX.Protocol;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Клиент PRUDP поверх сырого соединения WebSocket: имитирует консоль на собственных данных.
/// </summary>
internal sealed class PrudpTestClient(RawWebSocketClient socket, ProtocolServices services) : IDisposable
{
    /// <summary>Синтетический ключ доступа для сквозных тестов.</summary>
    public const string AccessKey = "integration-test-access-key";

    /// <summary>Предел ожидания одного пакета от сервера.</summary>
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Тишина после последнего пакета, которая означает конец ответа.</summary>
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromSeconds(1);

    /// <summary>Сырой клиент WebSocket, если тесту нужен доступ к кадрам.</summary>
    public RawWebSocketClient Socket => socket;

    /// <summary>Открывает соединение WebSocket и создаёт поверх него клиент PRUDP.</summary>
    public static async Task<PrudpTestClient> ConnectAsync(
        IPEndPoint endPoint,
        System.Security.Cryptography.X509Certificates.X509Certificate2 certificate,
        ProtocolServices services)
    {
        var socket = await RawWebSocketClient.ConnectAsync(endPoint, certificate, "dGhlIHNhbXBsZSBub25jZQ==");
        return new PrudpTestClient(socket, services);
    }

    /// <summary>Отправляет несколько пакетов одним двоичным сообщением, буфером пакетов.</summary>
    public async Task SendAsync(params PrudpPacket[] packets)
    {
        var buffer = new List<byte>();
        foreach (var packet in packets)
        {
            buffer.AddRange(services.PacketEncoder.Encode(packet));
        }

        await socket.SendBinaryAsync(buffer.ToArray());
    }

    /// <summary>Читает пакет сервера: одно двоичное сообщение с ровно одним пакетом.</summary>
    public async Task<PrudpPacket> ReceivePacketAsync(
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        // Ожидание ограничено, чтобы тест не завис на пропавшем ответе.
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limited.CancelAfter(timeout ?? ReadTimeout);
        var (opcode, payload) = await socket.ReceiveAsync(limited.Token);
        Assert.Equal(WebSocketFrame.BinaryOpcode, opcode);
        return Assert.Single(services.PacketDecoder.DecodePackets(payload).Packets);
    }

    /// <summary>Проводит SYN и CONNECT с заданным билетом и возвращает ответ на CONNECT.</summary>
    public async Task<PrudpPacket> ConnectAsync(byte[] ticket, string accessKey = AccessKey)
    {
        await SendAsync(TestPackets.Syn());
        var synAck = await ReceivePacketAsync();
        await SendAsync(TestPackets.Connect(accessKey, synAck.ConnectionSignature, ticket, services.PacketSignatures));
        return await ReceivePacketAsync();
    }

    /// <summary>Отправляет запрос RMC и читает ответ на него.</summary>
    public async Task<CallResult> CallAsync(
        ushort packetId,
        RmcMessage request,
        CancellationToken cancellationToken = default)
    {
        await SendAsync(TestPackets.Data(packetId, services.RmcEncoder.Encode(request)));
        return await ReadResponseAsync(cancellationToken);
    }

    /// <summary>
    /// Читает всё, что сервер пришлёт, пока не наступит тишина: подтверждения, фрагменты
    /// сообщения и разобранный ответ. Тишина нужна потому, что ответа может не быть:
    /// например, на повтор пакета сервер шлёт только подтверждение.
    /// </summary>
    public async Task<CallResult> ReadResponseAsync(CancellationToken cancellationToken = default)
    {
        var result = new CallResult();
        var fragments = new List<PrudpPacket>();
        var acks = new List<ushort>();
        while (true)
        {
            PrudpPacket packet;
            try
            {
                packet = await ReceivePacketAsync(QuietPeriod, cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                break;
            }

            if (packet.Type == PrudpPacketType.Ping)
            {
                continue;
            }

            if (packet.HasFlag(PrudpFlags.Ack))
            {
                acks.Add(packet.PacketId);
                continue;
            }

            fragments.Add(packet);
            if (packet.FragmentId == 0)
            {
                break;
            }
        }

        result.Acks = acks;
        result.Fragments = fragments;
        if (fragments.Count > 0)
        {
            var payload = fragments.SelectMany(fragment => fragment.Payload).ToArray();
            var parsed = services.RmcDecoder.Parse(services.Settings, payload);
            result.Response = parsed.Message;
            result.ParseError = parsed.Error;
        }

        return result;
    }

    /// <summary>Отправляет подтверждение с заданным номером пакета.</summary>
    public Task AckAsync(ushort packetId) => SendAsync(TestPackets.SingleAck(packetId));

    /// <summary>Закрывает соединение.</summary>
    public void Dispose() => socket.Dispose();
}
