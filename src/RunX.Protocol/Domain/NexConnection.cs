using System.Net;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Соединение поверх одного транспорта: жизненный цикл, таймеры и отправка сообщений.
/// Создаётся сервером; потребитель работает через его хуки и обработчики.
/// </summary>
/// <remarks>
/// Пакеты одного соединения обрабатываются строго последовательно: чтение транспорта, проверки
/// таймеров и закрытие идут под одним семафором, поэтому состояние соединения защищено от гонок.
/// Отправка сообщений идёт мимо этого семафора: её можно вызывать из любого обработчика,
/// в том числе для чужого соединения, без взаимного ожидания.
/// </remarks>
public sealed class NexConnection
{
    private const int ReceiveChunkSize = 16 * 1024;

    private readonly NexServer _server;
    private readonly ITransportConnection _transport;
    private readonly OutgoingChannel _outgoing;
    private readonly InboundPacketHandler _inbound;
    private readonly SemaphoreSlim _inboundGate = new(1, 1);
    private readonly TaskCompletionSource _completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TimeSpan _createdAt;
    private TimeSpan _lastInboundAt;
    private TimeSpan _lastPingAt;
    private ushort _pingSequence = 1;
    private int _closeRequest;
    private int _running;
    private int _state;

    internal NexConnection(NexServer server, ITransportConnection transport)
    {
        _server = server;
        _transport = transport;
        _outgoing = new OutgoingChannel(transport, server.Services, server.Options, server.Clock);
        _inbound = new InboundPacketHandler(this);
        _createdAt = server.Clock.Now;
        _lastInboundAt = _createdAt;
    }

    /// <summary>Номер соединения в реестре сервера. Присваивается при добавлении в реестр.</summary>
    public uint Id { get; internal set; }

    /// <summary>Текущее состояние.</summary>
    public NexConnectionState State => (NexConnectionState)Volatile.Read(ref _state);

    /// <summary>Рукопожатие завершено, и соединение ещё не закрыто.</summary>
    public bool IsConnected => State == NexConnectionState.Connected;

    /// <summary>Настройки протокола соединения: по ним обработчики собирают ответы.</summary>
    public NexSettings Settings => _server.Services.Settings;

    /// <summary>PID пользователя из билета: ноль, пока рукопожатие не завершено или проверка билета его не называет.</summary>
    public ulong Pid { get; private set; }

    /// <summary>Адреса станций соединения: их сообщает клиент, читают обработчики других соединений.</summary>
    public ConnectionStations Stations { get; } = new();

    /// <summary>
    /// Адрес удалённой стороны транспорта: адрес клиента из PROXY-заголовка, если транспорт принял
    /// соединение от доверенного прокси, иначе адрес пира. null, если адрес неизвестен.
    /// </summary>
    /// <remarks>Адрес относится к потенциально персональным данным: в журнал он попадает только в минимизированном виде.</remarks>
    public EndPoint? RemoteEndPoint => _transport.RemoteEndPoint;

    /// <summary>Причина закрытия. null, пока соединение не закрыто.</summary>
    public NexCloseReason? CloseReason { get; private set; }

    /// <summary>
    /// Завершается, когда соединение закрыто: транспорт закрыт, хуки вызваны, реестр обновлён.
    /// </summary>
    public Task Completion => _completion.Task;

    internal NexServer Server => _server;

    internal OutgoingChannel Outgoing => _outgoing;

    // Соединение живо, пока не закрыто, даже если рукопожатие ещё не завершено.
    internal bool IsAlive => State != NexConnectionState.Closed;

    /// <summary>
    /// Просит закрыть соединение с указанной причиной. Вызов ничего не ждёт: транспорт
    /// закрывается сразу, а завершение работы соединения видно по <see cref="Completion"/>.
    /// Победает первая причина, повторные вызовы ничего не меняют. Метод безопасен
    /// из обработчиков и хуков.
    /// </summary>
    public void RequestClose(NexCloseReason reason)
    {
        // Ноль означает «никто не просил», поэтому причина хранится увеличенной на единицу.
        Interlocked.CompareExchange(ref _closeRequest, (int)reason + 1, 0);
        _transport.Close();
    }

    /// <summary>
    /// Отправляет сообщение RMC надёжными данными, при необходимости фрагментами.
    /// Закрытому и не установленному соединению ничего не отправляется.
    /// </summary>
    /// <exception cref="InvalidOperationException">Сообщение не помещается в 256 фрагментов.</exception>
    public Task SendRmcAsync(RmcMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        return SendAsync(token => _outgoing.SendRmcAsync(message, token), cancellationToken);
    }

    /// <summary>
    /// Отправляет уведомление: запрос ProcessNotificationEvent протокола уведомлений,
    /// который сервер шлёт клиенту. Закрытому и не установленному соединению ничего не отправляется.
    /// </summary>
    public Task SendNotificationAsync(ReadOnlyMemory<byte> body, CancellationToken cancellationToken) =>
        SendAsync(token => _outgoing.SendNotificationAsync(body, token), cancellationToken);

    /// <summary>Отправляет подтверждение с тем же типом, фрагментом и номером пакета. Нужно обработчикам нестандартных типов пакетов.</summary>
    public Task SendAckAsync(PrudpPacket acknowledged, CancellationToken cancellationToken) =>
        _outgoing.SendAckAsync(acknowledged, cancellationToken);

    // Читает транспорт до закрытия и обрабатывает прочитанное строго по порядку.
    internal async Task RunAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _running, 1) != 0)
        {
            throw new InvalidOperationException("Цикл соединения уже запущен.");
        }

        var buffer = new byte[ReceiveChunkSize];
        var reason = NexCloseReason.TransportClosed;

        try
        {
            while (IsAlive)
            {
                var read = await _transport.ReceiveAsync(buffer, cancellationToken);
                if (read == 0)
                {
                    break;
                }

                await _inboundGate.WaitAsync(cancellationToken);
                try
                {
                    await _inbound.ProcessAsync(buffer.AsMemory(0, read), cancellationToken);
                }
                finally
                {
                    _inboundGate.Release();
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            reason = NexCloseReason.Shutdown;
        }
        finally
        {
            await FinalizeAsync(reason);
        }
    }

    // Проверяет таймеры соединения: таймауты, ретрансмиссию и серверный PING.
    internal async Task CheckTimersAsync(TimeSpan now)
    {
        if (!IsAlive)
        {
            return;
        }

        // Занятый семафор означает, что соединение обрабатывает пакет: проверка вернётся следующим проходом.
        if (!await _inboundGate.WaitAsync(0))
        {
            return;
        }

        try
        {
            if (!IsAlive)
            {
                return;
            }

            var reason = GetTimeoutReason(now);
            if (reason is not null)
            {
                CloseCore(reason.Value);
                return;
            }

            if (!IsConnected)
            {
                return;
            }

            if (!await _outgoing.RetransmitDueAsync(now))
            {
                Log(ProtocolLogLevel.Warning, "исчерпаны повторные отправки без подтверждения.");
                CloseCore(NexCloseReason.RetransmissionsExhausted);
                return;
            }

            var pingInterval = _server.Options.PingInterval;
            if (pingInterval > TimeSpan.Zero && now - _lastPingAt >= pingInterval)
            {
                _lastPingAt = now;
                var ping = _outgoing.CreatePacket(PrudpPacketType.Ping, PrudpFlags.NeedAck, 0, _pingSequence);
                _pingSequence = unchecked((ushort)(_pingSequence + 1));
                await _outgoing.SendPacketAsync(ping, CancellationToken.None);
            }
        }
        finally
        {
            _inboundGate.Release();
        }
    }

    // Отмечает входящий пакет: отсчёт простоя начинается заново.
    internal void NoteInbound() => _lastInboundAt = _server.Clock.Now;

    // Переводит соединение в установленное состояние после принятого CONNECT и запоминает личность из билета.
    internal void MarkConnected(TicketValidationResult decision)
    {
        Pid = decision.PrincipalId;
        _lastPingAt = _server.Clock.Now;
        Volatile.Write(ref _state, (int)NexConnectionState.Connected);
        Log(ProtocolLogLevel.Information, "рукопожатие завершено.");
        _server.NotifyConnected(this);
    }

    // Закрывает соединение один раз: повторный вызов ничего не делает. Требует семафора приёма.
    internal void CloseCore(NexCloseReason reason)
    {
        if (!IsAlive)
        {
            return;
        }

        var wasConnected = IsConnected;
        Volatile.Write(ref _state, (int)NexConnectionState.Closed);
        CloseReason = reason;
        _inbound.Reset();
        _outgoing.Clear();
        _server.Remove(this);
        _transport.Close();
        Log(ProtocolLogLevel.Information, $"соединение закрыто: {reason}.");

        if (wasConnected)
        {
            _server.NotifyDisconnected(this);
        }

        _completion.TrySetResult();
    }

    internal void Log(ProtocolLogLevel level, string message) => _server.Log(level, this, message);

    // Отправляет сообщение и закрывает соединение, если клиент не подтверждает данные.
    private async Task SendAsync(Func<CancellationToken, Task<bool>> send, CancellationToken cancellationToken)
    {
        if (!IsConnected || await send(cancellationToken))
        {
            return;
        }

        Log(ProtocolLogLevel.Warning, "очередь подтверждений заполнена.");
        RequestClose(NexCloseReason.SendWindowExhausted);
    }

    private NexCloseReason? GetTimeoutReason(TimeSpan now)
    {
        var options = _server.Options;
        if (options.HandshakeTimeout > TimeSpan.Zero && !IsConnected && now - _createdAt >= options.HandshakeTimeout)
        {
            return NexCloseReason.HandshakeTimeout;
        }

        if (options.IdleTimeout > TimeSpan.Zero && now - _lastInboundAt >= options.IdleTimeout)
        {
            return NexCloseReason.IdleTimeout;
        }

        return null;
    }

    private async Task FinalizeAsync(NexCloseReason fallbackReason)
    {
        await _inboundGate.WaitAsync();
        try
        {
            var request = Volatile.Read(ref _closeRequest);
            CloseCore(request == 0 ? fallbackReason : (NexCloseReason)(request - 1));
        }
        finally
        {
            _inboundGate.Release();
        }
    }
}
