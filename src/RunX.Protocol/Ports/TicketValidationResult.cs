namespace RunX.Protocol.Ports;

/// <summary>
/// Решение проверки билета на этапе CONNECT: принять ли соединение, какой полезной нагрузкой
/// ответить в CONNECT+ACK и какого пользователя называет билет.
/// </summary>
public sealed class TicketValidationResult
{
    private TicketValidationResult(
        bool isAccepted,
        ReadOnlyMemory<byte> response,
        ulong principalId,
        string reason)
    {
        IsAccepted = isAccepted;
        Response = response;
        PrincipalId = principalId;
        Reason = reason;
    }

    /// <summary>
    /// Соединение принимается, <see cref="Response"/> уходит клиенту в CONNECT+ACK,
    /// <paramref name="principalId"/> становится PID соединения.
    /// </summary>
    public static TicketValidationResult Accept(ReadOnlyMemory<byte> response, ulong principalId = 0) =>
        new(true, response, principalId, string.Empty);

    /// <summary>Соединение не принимается, ответ клиенту не отправляется, причина не названа.</summary>
    public static TicketValidationResult Reject() => new(false, ReadOnlyMemory<byte>.Empty, 0, string.Empty);

    /// <summary>
    /// Соединение не принимается, ответ клиенту не отправляется. <paramref name="reason"/>
    /// попадает в журнал, поэтому в ней не должно быть ключей, билетов и данных запроса.
    /// </summary>
    public static TicketValidationResult Reject(string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        return new(false, ReadOnlyMemory<byte>.Empty, 0, reason);
    }

    /// <summary>Билет принят.</summary>
    public bool IsAccepted { get; }

    /// <summary>Полезная нагрузка ответа для CONNECT+ACK. Пустая, если билет не принят.</summary>
    public ReadOnlyMemory<byte> Response { get; }

    /// <summary>PID пользователя из билета. Ноль, если билет не принят или пользователя не называет.</summary>
    public ulong PrincipalId { get; }

    /// <summary>Причина отказа без секретов. Пустая, если билет принят или причина не названа.</summary>
    public string Reason { get; }
}
