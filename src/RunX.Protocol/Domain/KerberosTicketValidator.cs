using System.Text;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Проверка билета на защищённой точке. Полезная нагрузка CONNECT состоит из двух блобов:
/// билета сервера, зашифрованного ключом защищённой точки, и запроса, зашифрованного ключом
/// сессии из билета. Запрос содержит PID, номер соединения клиента и контрольное число;
/// ответ возвращает длину 4 и контрольное число, увеличенное на единицу, чем доказывает
/// клиенту, что сервер знает ключ сессии.
/// </summary>
/// <remarks>
/// Проверки идут по порядку: наличие билета, контрольная сумма и формат билета, размер
/// ключа сессии, метка времени и срок действия, контрольная сумма запроса, его размер
/// и совпадение PID запроса с PID билета. CONNECT без билета отклоняется: единственный
/// источник личности клиента, это билет.
/// Ключи, билеты и тела запросов в журнал не попадают: причина отказа называет только
/// ту проверку, которая не прошла.
/// </remarks>
public sealed class KerberosTicketValidator : ITicketValidator
{
    /// <summary>Поле длины в ответе CONNECT.</summary>
    public const uint ResponseLength = 4;

    /// <summary>
    /// Постоянная часть запроса в открытом виде сверх PID: номер соединения клиента (u32)
    /// и контрольное число (u32).
    /// </summary>
    public const int RequestFixedPartSize = 8;

    private readonly NexSettings _settings;
    private readonly SecureEndpointOptions _options;
    private readonly IStreamFactory _streams;
    private readonly IKerberosCrypto _kerberos;
    private readonly IProtocolClock _clock;
    private readonly byte[] _secureKey;

    /// <summary>Создаёт проверку билетов защищённой точки.</summary>
    public KerberosTicketValidator(
        NexSettings settings,
        SecureEndpointOptions options,
        IStreamFactory streams,
        IKerberosCrypto kerberos,
        IProtocolClock clock)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(streams);
        ArgumentNullException.ThrowIfNull(kerberos);
        ArgumentNullException.ThrowIfNull(clock);
        options.EnsureValid();

        _settings = settings;
        _options = options;
        _streams = streams;
        _kerberos = kerberos;
        _clock = clock;

        // Ключ защищённой точки выводится один раз: старая деривация делает десятки тысяч раундов MD5.
        _secureKey = kerberos.DeriveKey(
            Encoding.UTF8.GetBytes(options.Account.Password), options.Account.Pid, settings.KerberosKeyDerivation);
    }

    /// <inheritdoc />
    public ValueTask<TicketValidationResult> ValidateAsync(
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken) =>
        new(Validate(payload));

    // Проводит проверки по порядку и на первой не прошедшей возвращает отказ.
    private TicketValidationResult Validate(ReadOnlyMemory<byte> payload)
    {
        if (payload.IsEmpty)
        {
            return TicketValidationResult.Reject("билет отсутствует");
        }

        var reader = _streams.CreateReader(payload, _settings);
        var ticketData = reader.ReadBuffer();
        var requestData = reader.ReadBuffer();
        if (reader.HasError)
        {
            return TicketValidationResult.Reject("полезная нагрузка CONNECT не разобрана");
        }

        var ticket = ServerTicket.Decrypt(ticketData, _secureKey, _settings, _streams, _kerberos, out var failure);
        if (ticket is null)
        {
            return TicketValidationResult.Reject(failure ?? ServerTicket.MalformedFailure);
        }

        if (!ticket.Timestamp.TryToUniversalTime(out var issuedAt))
        {
            return TicketValidationResult.Reject("метка времени билета неисправна");
        }

        if (_clock.UtcNow - issuedAt > _options.TicketLifetime)
        {
            return TicketValidationResult.Reject("срок действия билета истёк");
        }

        if (!_kerberos.TryDecrypt(ticket.SessionKey, requestData, out var request))
        {
            return TicketValidationResult.Reject("запрос не расшифрован ключом сессии");
        }

        if (request.Length != _settings.PidSize + RequestFixedPartSize)
        {
            return TicketValidationResult.Reject("размер запроса неверен");
        }

        var requestReader = _streams.CreateReader(request, _settings);
        var pid = requestReader.ReadPid();
        _ = requestReader.ReadU32(); // Номер соединения клиента: серверу он не нужен.
        var check = requestReader.ReadU32();
        if (pid != ticket.Source)
        {
            return TicketValidationResult.Reject("PID запроса не совпадает с PID билета");
        }

        var writer = _streams.CreateWriter(_settings);
        writer.WriteU32(ResponseLength);
        writer.WriteU32(unchecked(check + 1));
        return TicketValidationResult.Accept(writer.ToArray(), ticket.Source);
    }
}
