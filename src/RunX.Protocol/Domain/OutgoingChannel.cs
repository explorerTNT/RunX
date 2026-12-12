using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Исходящий канал соединения: отправка пакетов и сообщений RMC в транспорт, очередь надёжных
/// пакетов до подтверждения и их ретрансмиссия.
/// </summary>
/// <remarks>
/// Надёжное сообщение отправляется целиком под одним семафором, поэтому фрагменты разных
/// сообщений не перемешиваются. Очередь подтверждений защищена отдельной короткой блокировкой:
/// её меняют и отправитель, и поток приёма, снимающий пакеты по подтверждениям. Пакет
/// ставится в очередь до отправки: иначе подтверждение может прийти раньше регистрации,
/// и пакет будет повторяться вечно.
/// </remarks>
public sealed class OutgoingChannel
{
    private readonly ITransportConnection _transport;
    private readonly ProtocolServices _services;
    private readonly NexServerOptions _options;
    private readonly IProtocolClock _clock;
    private readonly SemaphoreSlim _messageGate = new(1, 1);
    private readonly object _outboxLock = new();
    private readonly ReliableOutbox _outbox = new();
    private PrudpRoute _route;
    private uint _notificationCounter;

    /// <summary>Создаёт канал, который кодирует пакеты сервисами протокола и пишет их в транспорт.</summary>
    public OutgoingChannel(
        ITransportConnection transport,
        ProtocolServices services,
        NexServerOptions options,
        IProtocolClock clock)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(clock);

        _transport = transport;
        _services = services;
        _options = options;
        _clock = clock;
    }

    /// <summary>Число надёжных пакетов, ожидающих подтверждения.</summary>
    public int PendingCount
    {
        get
        {
            lock (_outboxLock)
            {
                return _outbox.Count;
            }
        }
    }

    /// <summary>Задаёт адресацию исходящих пакетов.</summary>
    public void SetRoute(PrudpRoute route) => _route = route;

    /// <summary>Создаёт пустой пакет с адресацией соединения.</summary>
    public PrudpPacket CreatePacket(PrudpPacketType type, PrudpFlags flags, byte fragmentId = 0, ushort packetId = 0) =>
        _route.Create(type, flags, fragmentId, packetId);

    /// <summary>Отправляет пакет без постановки в очередь подтверждений: SYN+ACK, CONNECT+ACK, ACK, PING.</summary>
    public Task SendPacketAsync(PrudpPacket packet, CancellationToken cancellationToken) =>
        _transport.SendAsync(_services.PacketEncoder.Encode(packet), cancellationToken);

    /// <summary>Отправляет подтверждение, повторяющее тип, фрагмент и номер подтверждаемого пакета.</summary>
    public Task SendAckAsync(PrudpPacket acknowledged, CancellationToken cancellationToken) =>
        SendPacketAsync(
            CreatePacket(acknowledged.Type, PrudpFlags.Ack, acknowledged.FragmentId, acknowledged.PacketId),
            cancellationToken);

    /// <summary>Кодирует сообщение RMC и отправляет его надёжными данными. false, если очередь подтверждений заполнена.</summary>
    public async Task<bool> SendRmcAsync(RmcMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        return await SendDataAsync(_services.RmcEncoder.Encode(message), cancellationToken);
    }

    /// <summary>
    /// Отправляет уведомление: запрос ProcessNotificationEvent протокола уведомлений, который
    /// сервер шлёт клиенту. false, если очередь подтверждений заполнена.
    /// </summary>
    public Task<bool> SendNotificationAsync(ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
    {
        // Номер вызова остаётся в выделенном диапазоне уведомлений и заворачивается внутри него.
        var counter = (uint)Interlocked.Increment(ref _notificationCounter);
        var callId = RmcMessage.NotificationCallIdBase + (counter & 0xFFFF);
        return SendRmcAsync(RmcMessage.CreateNotification(_services.Settings, callId, body), cancellationToken);
    }

    /// <summary>Снимает с ожидания всё вплоть до базового номера включительно.</summary>
    public void Acknowledge(ushort baseSequence)
    {
        lock (_outboxLock)
        {
            _outbox.Acknowledge(baseSequence);
        }
    }

    /// <summary>Снимает с ожиданием пакеты сводного подтверждения.</summary>
    public void Acknowledge(MultiAck multiAck)
    {
        lock (_outboxLock)
        {
            _outbox.Acknowledge(multiAck);
        }
    }

    /// <summary>
    /// Отправляет данные надёжными пакетами DATA, при необходимости фрагментируя.
    /// Возвращает false, если очередь подтверждений заполнена: клиент не подтверждает данные.
    /// </summary>
    public async Task<bool> SendDataAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
    {
        var fragmentSize = _services.Settings.FragmentSize > 0
            ? _services.Settings.FragmentSize
            : OutgoingFragmenter.DefaultFragmentSize;
        var fragments = OutgoingFragmenter.Split(data, fragmentSize);
        await _messageGate.WaitAsync(cancellationToken);

        try
        {
            for (var index = 0; index < fragments.Count; index++)
            {
                var fragment = fragments[index];
                var packet = CreatePacket(
                    PrudpPacketType.Data,
                    PrudpFlags.Reliable | PrudpFlags.NeedAck,
                    fragment.FragmentId);
                packet.Payload = fragment.Chunk.ToArray();

                byte[] encoded;
                lock (_outboxLock)
                {
                    if (!_outbox.TryReserve(_options.MaxPendingPackets, out var sequence))
                    {
                        return false;
                    }

                    packet.PacketId = sequence;
                    encoded = _services.PacketEncoder.Encode(packet);
                    _outbox.Register(sequence, encoded, _clock.Now);
                }

                await _transport.SendAsync(encoded, cancellationToken);

                var isLast = index == fragments.Count - 1;
                if (!isLast && _options.FragmentPacing > TimeSpan.Zero)
                {
                    await _clock.DelayAsync(_options.FragmentPacing, cancellationToken);
                }
            }

            return true;
        }
        finally
        {
            _messageGate.Release();
        }
    }

    /// <summary>
    /// Повторно отправляет пакеты, у которых истекло время ожидания подтверждения.
    /// Возвращает false, если у какого-то пакета исчерпаны все повторные отправки.
    /// </summary>
    public async Task<bool> RetransmitDueAsync(TimeSpan now)
    {
        IReadOnlyList<byte[]> due;
        lock (_outboxLock)
        {
            var interval = _options.RetransmitInterval;
            if (!_outbox.TryTakeDue(now, interval, _options.MaxRetransmissions, out due))
            {
                return false;
            }
        }

        foreach (var encoded in due)
        {
            await _transport.SendAsync(encoded, CancellationToken.None);
        }

        return true;
    }

    /// <summary>Очищает очередь подтверждений.</summary>
    public void Clear()
    {
        lock (_outboxLock)
        {
            _outbox.Clear();
        }
    }
}
