using System.Diagnostics.CodeAnalysis;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Сервер игровых сессий: принимает транспортные соединения, ведёт их реестр, диспетчеризует
/// запросы RMC по номеру протокола и обслуживает соединения по таймеру.
/// </summary>
/// <remarks>
/// Хуки <see cref="OnConnect"/>, <see cref="OnDisconnect"/> и <see cref="OnRmc"/> задаются
/// до запуска и вызываются в потоке обработки соединения. Исключение хука или обработчика
/// соединение не разрывает.
/// </remarks>
public sealed class NexServer : IAsyncDisposable
{
    private readonly object _lifecycleGate = new();
    private readonly ProtocolServices _services;
    private readonly NexServerOptions _options;
    private readonly ITicketValidator _ticketValidator;
    private readonly IProtocolLog _log;
    private readonly IProtocolClock _clock;
    private readonly ConnectionRegistry _registry;
    private readonly RmcDispatcher _dispatcher;
    private Task? _maintenanceLoop;
    private CancellationTokenSource? _maintenanceCts;
    private bool _disposed;

    /// <summary>
    /// Создаёт сервер с заданными сервисами протокола, настройками и адаптерами.
    /// Проверка билета, журнал и время передаются портами.
    /// </summary>
    public NexServer(
        ProtocolServices services,
        NexServerOptions options,
        ITicketValidator ticketValidator,
        IProtocolLog log,
        IProtocolClock clock)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(ticketValidator);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(clock);
        options.EnsureValid();

        _services = services;
        _options = options;
        _ticketValidator = ticketValidator;
        _log = log;
        _clock = clock;
        _registry = new ConnectionRegistry(options.MaxConnections);
        _dispatcher = new RmcDispatcher(this);
    }

    /// <summary>Хук установленного соединения: вызывается один раз после принятого CONNECT.</summary>
    public Action<NexConnection>? OnConnect { get; set; }

    /// <summary>
    /// Хук закрытия установленного соединения: вызывается один раз после <see cref="OnConnect"/>.
    /// Для соединения, не завершившего рукопожатие, хуки не вызываются.
    /// </summary>
    public Action<NexConnection>? OnDisconnect { get; set; }

    /// <summary>
    /// Хук разбранного запроса RMC: вызывается до обработчика. Тело запроса содержит данные
    /// игрока, поэтому в журнал его не записывают.
    /// </summary>
    public Action<NexConnection, RmcMessage>? OnRmc { get; set; }

    /// <summary>Число соединений в реестре, включая не завершившие рукопожатие.</summary>
    public int ConnectionCount => _registry.Count;

    /// <summary>Копия списка соединений.</summary>
    public IReadOnlyList<NexConnection> Connections => _registry.Snapshot();

    internal ProtocolServices Services => _services;

    internal NexServerOptions Options => _options;

    internal ITicketValidator TicketValidator => _ticketValidator;

    internal IProtocolClock Clock => _clock;

    /// <summary>Регистрирует обработчик запросов протокола с заданным номером, заменяя прежний.</summary>
    public void RegisterHandler(ushort protocol, IRmcHandler handler) => _dispatcher.Register(protocol, handler);

    /// <summary>Ищет соединение по номеру.</summary>
    public bool TryGetConnection(uint id, [NotNullWhen(true)] out NexConnection? connection) =>
        _registry.TryGet(id, out connection);

    /// <summary>
    /// Принудительно отключает соединение по номеру. Соединение закрывается асинхронно:
    /// завершение его работы видно по <see cref="NexConnection.Completion"/>.
    /// </summary>
    public bool Kick(uint id)
    {
        if (!_registry.TryGet(id, out var connection))
        {
            return false;
        }

        connection.RequestClose(NexCloseReason.Kicked);
        return true;
    }

    /// <summary>Запускает фоновое обслуживание соединений: таймауты, ретрансмиссию и PING.</summary>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_lifecycleGate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_maintenanceLoop is not null)
            {
                throw new InvalidOperationException("Сервер уже запущен.");
            }

            var maintenanceCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _maintenanceCts = maintenanceCts;
            _maintenanceLoop = Task.Run(() => RunMaintenanceAsync(maintenanceCts.Token));
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Останавливает обслуживание и закрывает все соединения, дождавшись их завершения.
    /// Повторный вызов для остановленного сервера ничего не делает.
    /// </summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Task loop = Task.CompletedTask;
        CancellationTokenSource? maintenanceCts = null;

        lock (_lifecycleGate)
        {
            if (_maintenanceLoop is not null && _maintenanceCts is not null)
            {
                loop = _maintenanceLoop;
                maintenanceCts = _maintenanceCts;
            }

            _maintenanceLoop = null;
            _maintenanceCts = null;
        }

        maintenanceCts?.Cancel();
        await loop.WaitAsync(cancellationToken);

        var connections = _registry.Snapshot();
        foreach (var connection in connections)
        {
            connection.RequestClose(NexCloseReason.Shutdown);
        }

        await Task.WhenAll(connections.Select(connection => connection.Completion))
            .WaitAsync(cancellationToken);
        maintenanceCts?.Dispose();
    }

    /// <summary>
    /// Принимает транспортное соединение и работает с ним до закрытия. Если реестр заполнен,
    /// транспорт закрывается сразу. Сервер должен быть запущен <see cref="StartAsync"/>:
    /// иначе соединения никто не обслуживает по таймеру.
    /// </summary>
    public async Task AcceptAsync(ITransportConnection transport, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transport);

        lock (_lifecycleGate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_maintenanceLoop is null)
            {
                throw new InvalidOperationException("Сервер не запущен: сначала вызовите StartAsync.");
            }
        }

        var connection = new NexConnection(this, transport);
        if (!_registry.TryAdd(connection))
        {
            _log.Write(ProtocolLogLevel.Warning, "Превышен предел соединений: новое соединение закрыто.");
            transport.Close();
            return;
        }

        await connection.RunAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await StopAsync(CancellationToken.None);
    }

    // Обходит соединения по интервалу: таймауты, ретрансмиссия и серверный PING.
    private async Task RunMaintenanceAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await _clock.DelayAsync(_options.MaintenanceInterval, cancellationToken);
                var now = _clock.Now;

                foreach (var connection in _registry.Snapshot())
                {
                    try
                    {
                        await connection.CheckTimersAsync(now);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        _log.Write(
                            ProtocolLogLevel.Error,
                            $"Ошибка обслуживания соединения {connection.Id}: {ex.GetType().Name}.");
                    }
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Сервер останавливается: обход заканчивается.
        }
    }

    internal Task DispatchRmcAsync(
        NexConnection connection,
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken) =>
        _dispatcher.DispatchAsync(connection, payload, cancellationToken);

    internal void Log(ProtocolLogLevel level, NexConnection connection, string message) =>
        _log.Write(level, $"Соединение {connection.Id}: {message}");

    internal void Remove(NexConnection connection) => _registry.Remove(connection);

    internal void NotifyConnected(NexConnection connection) => InvokeHook(OnConnect, connection, "OnConnect");

    internal void NotifyDisconnected(NexConnection connection) => InvokeHook(OnDisconnect, connection, "OnDisconnect");

    internal void NotifyRmc(NexConnection connection, RmcMessage request) => InvokeRmcHook(connection, request);

    // Исключение хука журналируется, но не мешает соединению: хук не часть протокола.
    private void InvokeHook(Action<NexConnection>? hook, NexConnection connection, string name)
    {
        if (hook is null)
        {
            return;
        }

        try
        {
            hook(connection);
        }
        catch (Exception ex)
        {
            _log.Write(
                ProtocolLogLevel.Warning,
                $"Хук {name} соединения {connection.Id} выбросил исключение {ex.GetType().Name}.");
        }
    }

    private void InvokeRmcHook(NexConnection connection, RmcMessage request)
    {
        var hook = OnRmc;
        if (hook is null)
        {
            return;
        }

        try
        {
            hook(connection, request);
        }
        catch (Exception ex)
        {
            _log.Write(
                ProtocolLogLevel.Warning,
                $"Хук OnRmc соединения {connection.Id} выбросил исключение {ex.GetType().Name}.");
        }
    }
}
