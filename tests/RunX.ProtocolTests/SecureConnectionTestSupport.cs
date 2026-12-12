using System.Net;
using RunX.Protocol;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Помощники проверок протокола защищённого соединения: адреса станций, обработчик и тела
/// запросов. Адреса локальной сети и документации синтетические.
/// </summary>
internal static class SecureConnectionTestSupport
{
    /// <summary>Локальный адрес клиента.</summary>
    public const string LocalAddress = "192.168.10.7";

    /// <summary>Публичный адрес клиента из блока, зарезервированного для документации.</summary>
    public const string PublicAddress = "203.0.113.9";

    /// <summary>Адрес клиента, который видит транспорт: тоже из блока документации.</summary>
    public static readonly IPEndPoint TransportEndPoint = new(IPAddress.Parse("198.51.100.23"), 4242);

    /// <summary>Создаёт адрес станции с адресом, портом и произвольными параметрами.</summary>
    public static StationUrl Station(string address, int port, int type = 0)
    {
        var url = new StationUrl();
        url.Set("address", address);
        url.SetInt("port", port);
        url.SetInt("sid", 1);
        url.SetInt("type", type);
        return url;
    }

    /// <summary>Создаёт обработчик с заданной формой публичной станции.</summary>
    public static SecureConnectionHandler CreateHandler(
        byte publicStationType = 3,
        bool includePublicAddress = true,
        int maxStationUrls = 16) =>
        new(
            TestSupport.Services.Streams,
            new SecureConnectionOptions
            {
                PublicStationType = publicStationType,
                IncludePublicAddress = includePublicAddress,
                MaxStationUrls = maxStationUrls,
            });

    /// <summary>Открывает установленное соединение с PID из билета и адресом транспорта.</summary>
    public static async Task<NexConnection> OpenAsync(
        ConnectionHarness harness,
        EndPoint? remoteEndPoint = null,
        ulong pid = TicketTestData.UserPid)
    {
        harness.OnTicket(
            _ => new ValueTask<TicketValidationResult>(TicketValidationResult.Accept(ReadOnlyMemory<byte>.Empty, pid)));
        var connection = await harness.OpenAsync(remoteEndPoint);
        await harness.ConnectAsync(connection);
        Assert.Equal(NexConnectionState.Connected, connection.State);
        return connection;
    }

    /// <summary>Собирает тело запроса Register со списком адресов станций.</summary>
    public static byte[] RegisterBody(params StationUrl[] urls)
    {
        var writer = TestSupport.CreateWriter();
        writer.WriteList(urls, static (output, url) => output.WriteStationUrl(url));
        return writer.ToArray();
    }

    /// <summary>Собирает тело запроса ReplaceURL из заменяемой и новой станции.</summary>
    public static byte[] ReplaceBody(StationUrl target, StationUrl replacement)
    {
        var writer = TestSupport.CreateWriter();
        writer.WriteStationUrl(target);
        writer.WriteStationUrl(replacement);
        return writer.ToArray();
    }

    /// <summary>Вызывает метод протокола защищённого соединения и возвращает ответ.</summary>
    public static async Task<RmcMessage> InvokeAsync(
        NexConnection connection,
        SecureConnectionHandler handler,
        uint method,
        ReadOnlyMemory<byte> body)
    {
        var request = RmcMessage.CreateRequest(connection.Settings, ProtocolIds.SecureConnection, method, 7, body);
        var response = await handler.HandleAsync(connection, request, CancellationToken.None);
        Assert.NotNull(response);
        return response!;
    }

    /// <summary>
    /// Разбирает успешный ответ Register: код результата, номер соединения и публичная станция.
    /// </summary>
    public static (uint Result, uint ConnectionId, StationUrl Public) ReadRegisterReply(RmcMessage response)
    {
        var reader = TestSupport.CreateReader(response.Body);
        var result = reader.ReadU32();
        var connectionId = reader.ReadU32();
        var publicStation = reader.ReadStationUrl();
        TestSupport.AssertConsumed(reader);
        return (result, connectionId, publicStation);
    }
}
