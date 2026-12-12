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
/// двоичный кодек RMC, случайная подпись соединения и подпись пакета на MD5 и HMAC-MD5.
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
            new Md5PacketSignatureCalculator());
    }

    /// <summary>
    /// Создаёт сервер игровых сессий на заданных сервисах. Проверка билета и журнал
    /// передаются портами явным образом; время по умолчанию системное.
    /// </summary>
    public static NexServer CreateServer(
        ProtocolServices services,
        NexServerOptions options,
        ITicketValidator ticketValidator,
        IProtocolLog log,
        IProtocolClock? clock = null)
    {
        return new NexServer(services, options, ticketValidator, log, clock ?? new SystemProtocolClock());
    }

    /// <summary>
    /// Создаёт транспорт WebSocket поверх TLS: приём через TcpListener, SslStream
    /// и PROXY-протокол по настройкам.
    /// </summary>
    public static ITransportServer CreateWebSocketTransport(WebSocketTransportOptions options, IProtocolLog log) =>
        new WebSocketTransportServer(options, log);
}
