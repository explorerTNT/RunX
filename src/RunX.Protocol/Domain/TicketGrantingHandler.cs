using System.Text;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Обработчик протокола выдачи билетов (TicketGranting): Login, LoginEx и LoginWithContext.
/// По разрешённому входу выпускает билет: случайный ключ сессии, билет сервера под ключом
/// защищённой точки и билет клиента под ключом источника, который возвращается клиенту.
/// </summary>
/// <remarks>
/// Выдача одна и та же для всех трёх методов, различается раскладка ответа. Login и LoginEx
/// получают плоский ответ, где отказ записан кодом результата. LoginWithContext получает
/// структуру, а отказ оформлен ошибкой RMC.
/// Ключи, билеты, имена пользователей и тела запросов в журнал не попадают: обработчик
/// пишет только метод, исход и тип исключения. Обработчик может вызываться одновременно
/// для разных соединений.
/// </remarks>
public sealed class TicketGrantingHandler : IRmcHandler
{
    /// <summary>Номер метода Login.</summary>
    public const uint LoginMethod = 1;

    /// <summary>Номер метода LoginEx.</summary>
    public const uint LoginExMethod = 2;

    /// <summary>Номер метода LoginWithContext.</summary>
    public const uint LoginWithContextMethod = 6;

    private readonly ProtocolServices _services;
    private readonly TicketGrantingOptions _options;
    private readonly IProtocolClock _clock;
    private readonly IProtocolLog _log;
    private readonly byte[] _secureKey;

    /// <summary>Создаёт обработчик точки выдачи билетов.</summary>
    public TicketGrantingHandler(
        ProtocolServices services,
        TicketGrantingOptions options,
        IProtocolClock clock,
        IProtocolLog log)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(log);
        options.EnsureValid();

        _services = services;
        _options = options;
        _clock = clock;
        _log = log;

        // Ключ защищённой точки выводится один раз: старая деривация делает десятки тысяч раундов MD5.
        _secureKey = services.Kerberos.DeriveKey(
            Encoding.UTF8.GetBytes(options.Secure.Password), options.Secure.Pid, services.Settings.KerberosKeyDerivation);
    }

    /// <inheritdoc />
    public async ValueTask<RmcMessage?> HandleAsync(
        NexConnection connection,
        RmcMessage request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(request);

        switch (request.Method)
        {
            case LoginMethod or LoginExMethod:
                return await HandleLoginAsync(connection, request, cancellationToken);

            case LoginWithContextMethod:
                return await HandleLoginWithContextAsync(connection, request, cancellationToken);

            default:
                return RmcMessage.CreateNotImplemented(request.Settings, request.Protocol, request.CallId);
        }
    }

    // Отвечает на Login и LoginEx плоской раскладкой, где отказ записан кодом результата.
    private async Task<RmcMessage> HandleLoginAsync(
        NexConnection connection,
        RmcMessage request,
        CancellationToken cancellationToken)
    {
        var settings = request.Settings;
        var login = ReadLogin(connection, request, withContext: false);
        if (login is null)
        {
            return RmcMessage.CreateError(settings, request.Protocol, request.CallId, ResultCodes.CoreInvalidArgument);
        }

        var issued = await IssueAsync(connection, request.Method, login, cancellationToken);
        var allowed = issued.Error == 0;
        var response = new LoginResponse
        {
            Result = allowed ? ResultCodes.CoreSuccess : NexResult.ErrorResult(issued.Error).Code,
            Pid = allowed ? issued.Authorization.Pid : 0,
            Ticket = issued.Ticket,
            ConnectionData = CreateConnectionData(),
            ServerName = _options.ServerName,
            SourceKey = allowed ? ToHex(issued.Authorization.SourceKey) : string.Empty,
        };

        var writer = _services.Streams.CreateWriter(settings);
        response.Write(writer);
        return RmcMessage.CreateSuccess(settings, request.Protocol, request.Method, request.CallId, writer.ToArray());
    }

    // Отвечает на LoginWithContext структурой в рамке, а отказ оформляет ошибкой RMC.
    private async Task<RmcMessage> HandleLoginWithContextAsync(
        NexConnection connection,
        RmcMessage request,
        CancellationToken cancellationToken)
    {
        var settings = request.Settings;
        var login = ReadLogin(connection, request, withContext: true);
        if (login is null)
        {
            return RmcMessage.CreateError(settings, request.Protocol, request.CallId, ResultCodes.CoreInvalidArgument);
        }

        var issued = await IssueAsync(connection, request.Method, login, cancellationToken);
        if (issued.Error != 0)
        {
            return RmcMessage.CreateError(settings, request.Protocol, request.CallId, issued.Error);
        }

        var response = new LoginWithContextResponse
        {
            Pid = issued.Authorization.Pid,
            Ticket = issued.Ticket,
            ServiceNodeUrl = _options.SecureStationUrl,
            ServerTime = NexDateTime.FromUniversalTime(_clock.UtcNow),
            ServerName = _options.ServerName,
            SourceKey = ToHex(issued.Authorization.SourceKey),
        };

        var writer = _services.Streams.CreateWriter(settings);
        response.Write(writer, _services.Streams);
        return RmcMessage.CreateSuccess(settings, request.Protocol, request.Method, request.CallId, writer.ToArray());
    }

    // Разбирает тело запроса входа. null записывается в журнал без имени пользователя и тела.
    private LoginRequest? ReadLogin(NexConnection connection, RmcMessage request, bool withContext)
    {
        var reader = _services.Streams.CreateReader(request.Body, _services.Settings);
        var login = withContext ? LoginRequest.ReadWithContext(reader) : LoginRequest.Read(reader);
        if (login is null)
        {
            _log.Write(
                ProtocolLogLevel.Warning,
                $"Соединение {connection.Id}: тело запроса входа (метод {request.Method}) не разобрано.");
        }

        return login;
    }

    // Выпускает билет для разрешённого входа. Error равен нулю, только если билет выпущен.
    private async Task<(byte[] Ticket, LoginAuthorization Authorization, uint Error)> IssueAsync(
        NexConnection connection,
        uint method,
        LoginRequest login,
        CancellationToken cancellationToken)
    {
        LoginAuthorization authorization;
        byte[] ticket;
        try
        {
            authorization = await _options.Authorizer.AuthorizeAsync(login.Username, login.ExtraData, cancellationToken);
            if (!authorization.IsAllowed)
            {
                _log.Write(ProtocolLogLevel.Warning, $"Соединение {connection.Id}: вход методом {method} не разрешён.");
                return ([], authorization, ResultCodes.AuthTokenParseError);
            }

            ticket = BuildTicket(authorization);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Тип исключения безопасен для журнала, его сообщение может содержать данные запроса.
            _log.Write(
                ProtocolLogLevel.Warning,
                $"Соединение {connection.Id}: билет методом {method} не выпущен, исключение {ex.GetType().Name}.");
            return ([], LoginAuthorization.Deny(), ResultCodes.AuthUnknown);
        }

        _log.Write(ProtocolLogLevel.Information, $"Соединение {connection.Id}: билет выпущен методом {method}.");
        return (ticket, authorization, 0);
    }

    // Собирает билет: ключ сессии берётся у стойкого генератора через порт.
    private byte[] BuildTicket(LoginAuthorization authorization)
    {
        ArgumentNullException.ThrowIfNull(authorization);

        var sourceKey = authorization.SourceKey.ToArray();
        if (sourceKey.Length == 0)
        {
            throw new InvalidOperationException("Ключ источника, возвращённый разрешением пользователя, пуст.");
        }

        var settings = _services.Settings;
        var sessionKey = _services.SecureRandom.GetBytes(settings.KerberosKeySize);
        var serverTicket = new ServerTicket
        {
            Timestamp = NexDateTime.FromUniversalTime(_clock.UtcNow),
            Source = authorization.Pid,
            SessionKey = sessionKey,
        };

        return new ClientTicket
        {
            SessionKey = sessionKey,
            Target = _options.Secure.Pid,
            Internal = serverTicket.Encrypt(
                _secureKey, settings, _services.Streams, _services.Kerberos, _services.SecureRandom),
        }.Encrypt(sourceKey, settings, _services.Streams, _services.Kerberos);
    }

    private RvConnectionData CreateConnectionData() => new()
    {
        MainStation = _options.SecureStationUrl,
        SpecialProtocols = _options.SpecialProtocols,
        SpecialStation = new StationUrl(),
        ServerTime = NexDateTime.FromUniversalTime(_clock.UtcNow),
    };

    // Ключ источника возвращается клиенту строчными шестнадцатеричными цифрами.
    private static string ToHex(ReadOnlyMemory<byte> bytes) => Convert.ToHexString(bytes.Span).ToLowerInvariant();
}
