using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Проверка билета, которая принимает любой CONNECT и отвечает пустой полезной нагрузкой.
/// Установленной личности клиента она не даёт, поэтому доступна только тестовым сборкам
/// через InternalsVisibleTo и фабрике для точки выдачи билетов, где билета ещё нет.
/// Защищённая точка использует доменную проверку <c>KerberosTicketValidator</c>.
/// </summary>
internal sealed class InsecureTicketValidator : ITicketValidator
{
    /// <inheritdoc />
    public ValueTask<TicketValidationResult> ValidateAsync(
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken) =>
        new(TicketValidationResult.Accept(ReadOnlyMemory<byte>.Empty));
}
