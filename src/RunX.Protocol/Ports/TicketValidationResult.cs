namespace RunX.Protocol.Ports;

/// <summary>
/// Решение проверки билета на этапе CONNECT: принять ли соединение и какой полезной нагрузкой
/// ответить в CONNECT+ACK.
/// </summary>
public sealed class TicketValidationResult
{
    private TicketValidationResult(bool isAccepted, ReadOnlyMemory<byte> response)
    {
        IsAccepted = isAccepted;
        Response = response;
    }

    /// <summary>Соединение принимается, <see cref="Response"/> уходит клиенту в CONNECT+ACK.</summary>
    public static TicketValidationResult Accept(ReadOnlyMemory<byte> response) => new(true, response);

    /// <summary>Соединение не принимается, ответ клиенту не отправляется.</summary>
    public static TicketValidationResult Reject() => new(false, ReadOnlyMemory<byte>.Empty);

    /// <summary>Билет принят.</summary>
    public bool IsAccepted { get; }

    /// <summary>Полезная нагрузка ответа для CONNECT+ACK. Пустая, если билет не принят.</summary>
    public ReadOnlyMemory<byte> Response { get; }
}
