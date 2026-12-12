using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.Protocol;

/// <summary>
/// Фабрика конфигурации протокола: единственное место, где ядро соединяется с адаптерами.
/// Ядро (домен и порты) не ссылается на адаптеры, поэтому транспорт, криптография и сериализация
/// заменяются без правки ядра: достаточно собрать другой набор сервисов.
/// </summary>
/// <remarks>
/// Набор по умолчанию: двоичные потоковые читатель и писатель, двоичный кодек PRUDP-Lite,
/// двоичный кодек RMC, случайная подпись соединения, подпись пакета на MD5 и HMAC-MD5,
/// системный стойкий генератор и криптография билетов на MD5, HMAC-MD5 и RC4.
/// Для собственных адаптеров создайте <see cref="ProtocolServices"/> напрямую.
/// </remarks>
public static class ProtocolModule
{
    /// <summary>
    /// Создаёт набор сервисов протокола по умолчанию для заданных настроек.
    /// </summary>
    public static ProtocolServices CreateServices(NexSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        IStreamFactory streams = new BinaryStreamFactory();

        // Каждый кодек реализует оба своих порта: кодировщик и декодер.
        PrudpLiteCodec packets = new();
        RmcCodec rmc = new(streams);

        return new ProtocolServices(
            settings,
            streams,
            packets,
            packets,
            rmc,
            rmc,
            new RandomConnectionSignatureProvider(),
            new Md5PacketSignatureCalculator(),
            new SecureRandom(),
            new KerberosCrypto());
    }

    /// <summary>
    /// Создаёт сервер защищённой точки с настоящей проверкой билета: CONNECT без действующего
    /// билета отклоняется, а PID пользователя берётся из билета.
    /// </summary>
    public static NexServer CreateSecureServer(
        ProtocolServices services,
        NexServerOptions options,
        SecureEndpointOptions secure,
        IProtocolLog log,
        IProtocolClock? clock = null)
    {
        ArgumentNullException.ThrowIfNull(secure);

        var effectiveClock = clock ?? new SystemProtocolClock();
        EnsureAccessKey(services);
        var validator = new KerberosTicketValidator(
            services.Settings, secure, services.Streams, services.Kerberos, effectiveClock);
        return new NexServer(services, options, validator, log, effectiveClock);
    }

    /// <summary>
    /// Создаёт сервер точки выдачи билетов: билет на этой точке ещё не существует, поэтому
    /// полезная нагрузка CONNECT не проверяется, а протокол выдачи билетов подключён.
    /// </summary>
    public static NexServer CreateTicketGrantingServer(
        ProtocolServices services,
        NexServerOptions options,
        TicketGrantingOptions granting,
        IProtocolLog log,
        IProtocolClock? clock = null)
    {
        ArgumentNullException.ThrowIfNull(granting);

        var effectiveClock = clock ?? new SystemProtocolClock();
        EnsureAccessKey(services);
        var server = new NexServer(services, options, new InsecureTicketValidator(), log, effectiveClock);
        server.RegisterHandler(ProtocolIds.TicketGranting, new TicketGrantingHandler(services, granting, effectiveClock, log));
        return server;
    }

    /// <summary>
    /// Создаёт сервер игровых сессий на заданных сервисах. Проверка билета и журнал
    /// передаются портами явным образом; время по умолчанию системное.
    /// </summary>
    /// <remarks>
    /// Предназначен для тестов и собственных проверок билета. Для боевого сервера подходят
    /// <see cref="CreateSecureServer"/> и <see cref="CreateTicketGrantingServer"/>.
    /// </remarks>
    public static NexServer CreateServer(
        ProtocolServices services,
        NexServerOptions options,
        ITicketValidator ticketValidator,
        IProtocolLog log,
        IProtocolClock? clock = null)
    {
        return new NexServer(services, options, ticketValidator, log, clock ?? new SystemProtocolClock());
    }

    /// <summary>Создаёт обработчик протокола защищённого соединения с заданной формой публичной станции.</summary>
    public static SecureConnectionHandler CreateSecureConnectionHandler(
        ProtocolServices services,
        SecureConnectionOptions options) =>
        new(services.Streams, options);

    /// <summary>Создаёт обработчик нестандартного типа пакета, который только подтверждает пакеты.</summary>
    public static ICustomPacketHandler CreateAcknowledgingPacketHandler() => new AcknowledgingPacketHandler();

    /// <summary>
    /// Создаёт транспорт WebSocket поверх TLS: приём через TcpListener, SslStream
    /// и PROXY-протокол по настройкам.
    /// </summary>
    public static ITransportServer CreateWebSocketTransport(WebSocketTransportOptions options, IProtocolLog log) =>
        new WebSocketTransportServer(options, log);

    // Ключ доступа без значения по умолчания: с пустым ключом подпись CONNECT подделывает кто угодно.
    private static void EnsureAccessKey(ProtocolServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (services.Settings.AccessKey.Length == 0)
        {
            throw new ArgumentException("Ключ доступа не задан в настройках NEX.", nameof(services));
        }
    }
}
