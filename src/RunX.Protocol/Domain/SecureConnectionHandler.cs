using System.Globalization;
using System.Net;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Обработчик протокола защищённого соединения (SecureConnection): Register, RegisterEx
/// и ReplaceURL. Клиент сообщает адреса своих станций, сервер дополняет их PID и номером
/// соединения, выбирает локальную и публичную станции и запоминает их на соединении.
/// </summary>
/// <remarks>
/// Адреса станций содержат IP-адрес игрока, потенциально персональные данные, поэтому
/// обработчик ничего из них в журнал не пишет. Тело запроса с ошибкой чтения отвергается
/// ответом с кодом <see cref="ResultCodes.CoreInvalidArgument"/>.
/// Обработчик может вызываться одновременно для разных соединений.
/// </remarks>
public sealed class SecureConnectionHandler : IRmcHandler
{
    /// <summary>Номер метода Register.</summary>
    public const uint RegisterMethod = 0x1;

    /// <summary>Номер метода RegisterEx.</summary>
    public const uint RegisterExMethod = 0x4;

    /// <summary>Номер метода ReplaceURL.</summary>
    public const uint ReplaceUrlMethod = 0x7;

    private const string PidParameter = "PID";

    private const string ConnectionIdParameter = "RVCID";

    private const string TypeParameter = "type";

    private const string AddressParameter = "address";

    private const string PortParameter = "port";

    private const string PublicAddressParameter = "Pa";

    private readonly IStreamFactory _streams;
    private readonly SecureConnectionOptions _options;

    /// <summary>Создаёт обработчик с заданной формой публичной станции.</summary>
    public SecureConnectionHandler(IStreamFactory streams, SecureConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(streams);
        ArgumentNullException.ThrowIfNull(options);
        options.EnsureValid();

        _streams = streams;
        _options = options;
    }

    /// <inheritdoc />
    public ValueTask<RmcMessage?> HandleAsync(
        NexConnection connection,
        RmcMessage request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(request);

        switch (request.Method)
        {
            case RegisterMethod or RegisterExMethod:
                return new(HandleRegister(connection, request));

            case ReplaceUrlMethod:
                return new(HandleReplaceUrl(connection, request));

            default:
                return new(RmcMessage.CreateNotImplemented(request.Settings, request.Protocol, request.CallId));
        }
    }

    // Register и RegisterEx разбираются одинаково: список адресов станций.
    private RmcMessage HandleRegister(NexConnection connection, RmcMessage request)
    {
        var reader = _streams.CreateReader(request.Body, request.Settings);
        var urls = reader.ReadList(item => item.ReadStationUrl());
        if (reader.HasError || urls.Count > _options.MaxStationUrls)
        {
            return RmcMessage.CreateError(request.Settings, request.Protocol, request.CallId, ResultCodes.CoreInvalidArgument);
        }

        var (local, publicStation) = StationSelector.Select(urls);
        local ??= new StationUrl();

        // Публичной станции клиент не прислал: она строится копированием локальной, чтобы
        // сохранить все её параметры, и направляется на адрес клиента, который видит транспорт.
        var derivedPublic = publicStation is null;
        if (publicStation is null)
        {
            publicStation = local.Copy();
            PointToClient(publicStation, connection.RemoteEndPoint);
        }

        var pid = connection.Pid.ToString(CultureInfo.InvariantCulture);
        var connectionId = connection.Id.ToString(CultureInfo.InvariantCulture);
        local.Set(PidParameter, pid);
        publicStation.Set(PidParameter, pid);
        local.Set(ConnectionIdParameter, connectionId);
        publicStation.Set(ConnectionIdParameter, connectionId);

        // Тип публичной станции следует за версией клиентской библиотеки игры, а не за сервером.
        publicStation.SetInt(TypeParameter, _options.PublicStationType);
        if (_options.IncludePublicAddress)
        {
            // Pa повторяет адрес локальной станции. Для построенной публичной станции это
            // её новый адрес: локальная станция остаётся адресом локальной сети.
            var publicAddress = derivedPublic ? publicStation.Get(AddressParameter) : local.Get(AddressParameter);
            if (publicAddress.Length > 0)
            {
                publicStation.Set(PublicAddressParameter, publicAddress);
            }
        }

        connection.Stations.Set([local, publicStation]);

        var writer = _streams.CreateWriter(request.Settings);
        writer.WriteResult(ResultCodes.CoreSuccess);
        writer.WriteU32(connection.Id);
        writer.WriteString(publicStation.ToString());
        return RmcMessage.CreateSuccess(
            request.Settings, request.Protocol, request.Method, request.CallId, writer.ToArray());
    }

    // Заменяемая станция не используется: станции различаются по адресу, новая выигрывает для своего.
    private RmcMessage HandleReplaceUrl(NexConnection connection, RmcMessage request)
    {
        var reader = _streams.CreateReader(request.Body, request.Settings);
        _ = reader.ReadStationUrl();
        var replacement = reader.ReadStationUrl();
        if (reader.HasError)
        {
            return RmcMessage.CreateError(request.Settings, request.Protocol, request.CallId, ResultCodes.CoreInvalidArgument);
        }

        replacement.Set(PidParameter, connection.Pid.ToString(CultureInfo.InvariantCulture));

        // Набор пересобирается: по каждому адресу остаётся одна станция в порядке первого появления.
        var order = new List<string>();
        var byAddress = new Dictionary<string, StationUrl>();
        foreach (var station in connection.Stations.All())
        {
            var address = station.Get(AddressParameter);
            if (!byAddress.ContainsKey(address))
            {
                order.Add(address);
            }

            byAddress[address] = station;
        }

        var replacementAddress = replacement.Get(AddressParameter);
        if (!byAddress.ContainsKey(replacementAddress))
        {
            order.Add(replacementAddress);
        }

        byAddress[replacementAddress] = replacement;
        connection.Stations.Set(order.Select(address => byAddress[address]));

        return RmcMessage.CreateSuccess(
            request.Settings, request.Protocol, request.Method, request.CallId, ReadOnlyMemory<byte>.Empty);
    }

    // Направляет станцию на адрес клиента, который видит транспорт. Неизвестный адрес не меняет станцию.
    private static void PointToClient(StationUrl station, EndPoint? remoteEndPoint)
    {
        if (remoteEndPoint is IPEndPoint endPoint)
        {
            station.Set(AddressParameter, endPoint.Address.ToString());
            station.Set(PortParameter, endPoint.Port.ToString(CultureInfo.InvariantCulture));
        }
    }
}
