using System.Net;
using RunX.Protocol;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Стенд соединений: сервер с управляемым временем, журналом-перехватчиком и транспортом-заглушкой.
/// Соединения работают как настоящие, только байты не покидают память.
/// </summary>
internal sealed class ConnectionHarness : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly FakeTicketValidator? _tickets;
    private readonly Dictionary<uint, FakeTransportConnection> _transports = [];
    private FakeTransportConnection _transport = null!;
    private NexConnection _connection = null!;
    private bool _started;

    /// <summary>Управляемые часы стенда: заданные извне или собственные.</summary>
    public ManualClock Clock { get; }

    public CapturingLog Log { get; } = new();

    public NexServerOptions Options { get; }

    public NexServer Server { get; }

    /// <summary>Пакеты, отправленные последним открытым соединением, в порядке отправки.</summary>
    public IReadOnlyList<PrudpPacket> Sent => SentOf(_connection);

    /// <summary>
    /// Создаёт стенд. Без аргумента пауза между фрагментами выключена, чтобы сообщения
    /// отправлялись без ожидания. Без <paramref name="ticketValidator"/> работает заглушка
    /// проверки билетов, иначе заданная проверка: например, настоящая проверка билета.
    /// Часы можно передать извне, чтобы одна шкала времени досталась и проверке билета.
    /// </summary>
    public ConnectionHarness(
        Func<NexServerOptions>? createOptions = null,
        ITicketValidator? ticketValidator = null,
        ManualClock? clock = null)
    {
        Options = createOptions?.Invoke() ?? new NexServerOptions { FragmentPacing = TimeSpan.Zero };
        Clock = clock ?? new ManualClock();
        if (ticketValidator is null)
        {
            _tickets = new FakeTicketValidator();
            ticketValidator = _tickets;
        }

        Server = ProtocolModule.CreateServer(TestSupport.Services, Options, ticketValidator, Log, Clock);
    }

    /// <summary>Последний пакет, отправленный последним открытым соединением.</summary>
    public PrudpPacket LastSent() => Sent[^1];

    /// <summary>Пакеты, отправленные соединением, в порядке отправки.</summary>
    public IReadOnlyList<PrudpPacket> SentOf(NexConnection connection) =>
        TransportOf(connection).Sent.Select(PrudpTestData.DecodeSingle).ToArray();

    /// <summary>Транспорт-заглушка соединения.</summary>
    public FakeTransportConnection TransportOf(NexConnection connection) => _transports[connection.Id];

    /// <summary>Разбирает полезную нагрузку пакета как сообщение RMC.</summary>
    public RmcMessage ReadRmc(PrudpPacket packet)
    {
        var parsed = TestSupport.Services.RmcDecoder.Parse(TestSupport.SwitchSettings, packet.Payload);
        Assert.Null(parsed.Error);
        return parsed.Message!;
    }

    /// <summary>Билеты, дошедшие до проверки-заглушки.</summary>
    public IReadOnlyList<byte[]> TicketPayloads => _tickets?.Payloads ?? [];

    /// <summary>Задаёт поведение проверки билетов-заглушки.</summary>
    public void OnTicket(Func<ReadOnlyMemory<byte>, ValueTask<TicketValidationResult>> behavior)
    {
        if (_tickets is null)
        {
            throw new InvalidOperationException("Стенд создан с собственной проверкой билетов.");
        }

        _tickets.Behavior = behavior;
    }

    /// <summary>
    /// Открывает соединение и делает его текущим: транспорт принят сервером, рукопожатие ещё не начато.
    /// </summary>
    public Task<NexConnection> OpenAsync() => OpenAsync(remoteEndPoint: null);

    /// <summary>
    /// Открывает соединение с транспортом, который сообщает заданный адрес удалённой стороны.
    /// </summary>
    public async Task<NexConnection> OpenAsync(EndPoint? remoteEndPoint)
    {
        if (!_started)
        {
            await Server.StartAsync(_stop.Token);
            _started = true;
        }

        _transport = new FakeTransportConnection { Address = remoteEndPoint };
        _ = Server.AcceptAsync(_transport, _stop.Token);
        _connection = Server.Connections.Single(connection => !_transports.ContainsKey(connection.Id));
        _transports[_connection.Id] = _transport;
        return _connection;
    }

    /// <summary>Проводит рукопожатие SYN и CONNECT для соединения с заданным билетом.</summary>
    public async Task ConnectAsync(
        NexConnection connection,
        byte[]? ticket = null,
        string accessKey = TestSupport.AccessKey,
        PrudpFlags flags = PrudpFlags.NeedAck)
    {
        await SendToAsync(connection, PrudpTestData.Syn());
        var synAck = SentOf(connection)[^1];
        await SendToAsync(connection, PrudpTestData.Connect(accessKey, synAck.ConnectionSignature, ticket ?? [], flags));
    }

    /// <summary>Открывает соединение, проводит рукопожатие и возвращает установленное соединение.</summary>
    public async Task<NexConnection> OpenConnectedAsync(byte[]? ticket = null)
    {
        var connection = await OpenAsync();
        await ConnectAsync(connection, ticket);
        return connection;
    }

    /// <summary>Отправляет пакеты последнему открытому соединению одним буфером и ждёт обработки.</summary>
    public async Task SendAsync(params PrudpPacket[] packets) => await SendToAsync(_connection, packets);

    /// <summary>Отправляет пакеты соединению одним буфером и ждёт обработки или закрытия соединения.</summary>
    public Task SendToAsync(NexConnection connection, params PrudpPacket[] packets) =>
        TransportOf(connection).DeliverAsync(Join(packets), connection.Completion);

    /// <summary>Передаёт пакеты последнему открытому соединению, не дожидаясь обработки.</summary>
    public void Post(params PrudpPacket[] packets) => PostTo(_connection, packets);

    /// <summary>Передаёт пакеты соединению, не дожидаясь обработки: для блокирующих обработчиков.</summary>
    public void PostTo(NexConnection connection, params PrudpPacket[] packets) =>
        TransportOf(connection).Post(Join(packets));

    /// <summary>Отправляет сырые байты последнему открытому соединению: для порченых и разрезанных пакетов.</summary>
    public Task SendRawAsync(params byte[] bytes) =>
        _transport.DeliverAsync(bytes, _connection.Completion);

    /// <summary>Отправляет запрос RMC надёжными данными и ждёт обработки.</summary>
    public async Task SendRmcAsync(ushort packetId, RmcMessage request) =>
        await SendAsync(PrudpTestData.Data(packetId, TestSupport.Services.RmcEncoder.Encode(request)));

    /// <summary>Продвигает время на один обход обслуживания и ждёт его завершения.</summary>
    public async Task TickAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        // Обход должен ждать в часах, иначе продвижение времени придётся до его запуска.
        while (!Clock.HasPendingDelay)
        {
            await Task.Delay(10, timeout.Token);
        }

        var registration = Clock.NextRegistration;
        Clock.Advance(Options.MaintenanceInterval);
        await registration.WaitAsync(timeout.Token);
    }

    /// <summary>Ждёт, пока число пакетов, отправленных последним открытым соединением, не достигнет заданного.</summary>
    public Task WaitForSentAsync(int count) => WaitForSentAsync(_connection, count);

    /// <summary>Ждёт, пока число пакетов, отправленных соединением, не достигнет заданного.</summary>
    public async Task WaitForSentAsync(NexConnection connection, int count)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (TransportOf(connection).Sent.Count < count)
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    /// <summary>Продвигает время шагами по секунде, пока соединение не отправит заданное число пакетов.</summary>
    public async Task AdvanceUntilSentAsync(NexConnection connection, int count)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (TransportOf(connection).Sent.Count < count)
        {
            Clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(10, timeout.Token);
        }
    }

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
        await Server.StopAsync(CancellationToken.None);
        _stop.Dispose();
    }

    private static byte[] Join(PrudpPacket[] packets)
    {
        var buffer = new List<byte>();
        foreach (var packet in packets)
        {
            buffer.AddRange(PrudpTestData.Encode(packet));
        }

        return buffer.ToArray();
    }
}
