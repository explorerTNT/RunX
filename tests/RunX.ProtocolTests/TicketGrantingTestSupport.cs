using RunX.Protocol;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Помощники проверок точки выдачи билетов: настройки, запросы входа и вызов обработчика.
/// Все данные синтетические.
/// </summary>
internal static class TicketGrantingTestSupport
{
    /// <summary>Имя сервера в ответе.</summary>
    public const string ServerName = "RunX test";

    /// <summary>Имя пользователя в запросах.</summary>
    public const string Username = "player";

    /// <summary>Тип платформы в запросе LoginWithContext.</summary>
    public const uint PlatformType = 3;

    /// <summary>Номер вызова в запросах.</summary>
    public const uint CallId = 7;

    /// <summary>Дополнительные данные входа.</summary>
    public static readonly byte[] ExtraData = [0xEE, 0xDD, 0xCC];

    /// <summary>Адрес защищённой точки: адрес из блока, зарезервированного для документации.</summary>
    public static readonly StationUrl SecureStation = StationUrl.Parse("prudp:/address=203.0.113.9;port=60003");

    /// <summary>Ключ источника шестнадцатеричной строкой, как его ждёт клиент.</summary>
    public static readonly string SourceKeyHex = Convert.ToHexString(TicketTestData.SourceKey).ToLowerInvariant();

    /// <summary>Собирает сервисы профиля Switch с детерминированным источником случайных байт.</summary>
    public static ProtocolServices CreateServices(SequentialRandom random)
    {
        var services = TestSupport.Services;
        return new ProtocolServices(
            services.Settings,
            services.Streams,
            services.PacketEncoder,
            services.PacketDecoder,
            services.RmcEncoder,
            services.RmcDecoder,
            services.ConnectionSignatures,
            services.PacketSignatures,
            random,
            services.Kerberos);
    }

    /// <summary>Создаёт настройки точки выдачи с заданным разрешением пользователя.</summary>
    public static TicketGrantingOptions CreateOptions(ILoginAuthorizer authorizer) => new()
    {
        Secure = TicketTestData.Account,
        SecureStationUrl = SecureStation,
        SpecialProtocols = [1, 2],
        ServerName = ServerName,
        Authorizer = authorizer,
    };

    /// <summary>Создаёт обработчик точки выдачи на сервисах профиля Switch.</summary>
    public static TicketGrantingHandler CreateHandler(
        SequentialRandom random,
        ILoginAuthorizer authorizer,
        CapturingLog log,
        ManualClock clock) =>
        new(CreateServices(random), CreateOptions(authorizer), clock, log);

    /// <summary>
    /// Собирает тело запроса входа. Login и LoginEx содержат строку имени и дополнительные
    /// данные, LoginWithContext ещё заголовок структуры и тип платформы.
    /// </summary>
    public static byte[] BuildBody(uint method, string username = Username, byte[]? extraData = null)
    {
        var services = TestSupport.Services;
        var data = extraData ?? ExtraData;
        var writer = services.Streams.CreateWriter(services.Settings);
        if (method == TicketGrantingHandler.LoginWithContextMethod)
        {
            var content = services.Streams.CreateWriter(services.Settings);
            content.WriteU32(PlatformType);
            content.WriteString(username);
            content.Write(data);

            writer.WriteU8(1);
            writer.WriteU32((uint)content.Bytes.Length);
            writer.Write(content.Bytes.Span);
        }
        else
        {
            writer.WriteString(username);
            writer.Write(data);
        }

        return writer.ToArray();
    }

    /// <summary>Вызывает обработчик на соединении и возвращает ответ.</summary>
    public static async Task<RmcMessage> InvokeAsync(
        NexConnection connection,
        TicketGrantingHandler handler,
        uint method,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        var request = RmcMessage.CreateRequest(
            connection.Settings, ProtocolIds.TicketGranting, method, CallId, body);
        var response = await handler.HandleAsync(connection, request, cancellationToken);
        Assert.NotNull(response);
        return response!;
    }

    /// <summary>Разбирает ответ как клиент: Login и LoginEx плоско, LoginWithContext как структуру.</summary>
    public static LoginReply ReadReply(uint method, ReadOnlyMemory<byte> body)
    {
        var reader = TestSupport.CreateReader(body);
        return method == TicketGrantingHandler.LoginWithContextMethod
            ? LoginReply.ReadWithContext(reader)
            : LoginReply.ReadLogin(reader);
    }

    /// <summary>Расшифровывает билет клиента ключом источника, как это делает клиент.</summary>
    public static ClientTicket UnwrapClientTicket(LoginReply reply)
    {
        var services = TestSupport.Services;

        Assert.True(ClientTicket.TryDecrypt(
            reply.Ticket, Convert.FromHexString(reply.SourceKey), services.Settings, services.Streams, services.Kerberos,
            out var ticket));

        return ticket!;
    }
}
