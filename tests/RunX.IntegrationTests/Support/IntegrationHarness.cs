using System.Net;
using System.Security.Cryptography.X509Certificates;
using RunX.Protocol;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Стенд сквозных тестов: настоящий транспорт WebSocket поверх TLS с самоподписанным
/// сертификатом и настоящий сервер соединений. Слушает свободный порт на loopback.
/// </summary>
internal sealed class IntegrationHarness : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();

    private IntegrationHarness(
        NexServerOptions serverOptions,
        ProxyProtocolOptions proxyProtocol,
        TimeSpan handshakeTimeout)
    {
        Services = ProtocolModule.CreateServices(NexSettings.CreateSwitchProfile(PrudpTestClient.AccessKey, 40000));
        Certificate = TestCertificates.Create();
        Server = ProtocolModule.CreateServer(Services, serverOptions, new InsecureTicketValidator(), Log);
        Transport = (WebSocketTransportServer)ProtocolModule.CreateWebSocketTransport(
            new WebSocketTransportOptions
            {
                EndPoint = new IPEndPoint(IPAddress.Loopback, 0),
                Certificate = Certificate,
                ProxyProtocol = proxyProtocol,
                HandshakeTimeout = handshakeTimeout,
            },
            Log);
    }

    /// <summary>Сертификат сервера: по его отпечатку клиент доверяет TLS.</summary>
    public X509Certificate2 Certificate { get; }

    /// <summary>Записи сервера и транспорта.</summary>
    public CapturingLog Log { get; } = new();

    /// <summary>Сервисы протокола для сборки пакетов клиента.</summary>
    public ProtocolServices Services { get; }

    /// <summary>Сервер соединений.</summary>
    public NexServer Server { get; }

    /// <summary>Транспорт.</summary>
    public WebSocketTransportServer Transport { get; }

    /// <summary>Адрес, на котором слушает транспорт.</summary>
    public IPEndPoint EndPoint => (IPEndPoint)Transport.LocalEndPoint!;

    /// <summary>
    /// Запускает стенд. Без настроек пауза между фрагментами выключена, чтобы ответы
    /// приходили без ожидания.
    /// </summary>
    public static async Task<IntegrationHarness> StartAsync(
        Func<NexServerOptions>? createServerOptions = null,
        ProxyProtocolOptions? proxyProtocol = null,
        TimeSpan? handshakeTimeout = null)
    {
        var harness = new IntegrationHarness(
            createServerOptions?.Invoke() ?? new NexServerOptions { FragmentPacing = TimeSpan.Zero },
            proxyProtocol ?? new ProxyProtocolOptions(),
            handshakeTimeout ?? TimeSpan.FromSeconds(5));

        await harness.Server.StartAsync(harness._stop.Token);
        await harness.Transport.StartAsync(harness.Server.AcceptAsync, harness._stop.Token);
        return harness;
    }

    /// <summary>Подключает клиент PRUDP: SYN и CONNECT выполняет сам вызывающий код.</summary>
    public async Task<PrudpTestClient> ConnectClientAsync() =>
        await PrudpTestClient.ConnectAsync(EndPoint, Certificate, Services);

    /// <summary>Подключает сырой клиент WebSocket с заданным ключом рукопожатия.</summary>
    public Task<RawWebSocketClient> ConnectWebSocketAsync(
        string key = "dGhlIHNhbXBsZSBub25jZQ==",
        string? subprotocol = null,
        string? proxyHeader = null) =>
        RawWebSocketClient.ConnectAsync(EndPoint, Certificate, key, subprotocol, proxyHeader);

    /// <summary>Ждёт выполнения условия с пределом времени.</summary>
    public static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        await Transport.DisposeAsync();
        await Server.DisposeAsync();
        Certificate.Dispose();
        _stop.Dispose();
    }
}
