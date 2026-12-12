using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Проверка билета, которая принимает любой CONNECT и отвечает пустой полезной нагрузкой.
/// Подходит для стендов и тестов, где проверка не нужна. Установленной личности клиента
/// она не даёт: для боевого сервера нужен настоящий адаптер проверки.
/// </summary>
public sealed class InsecureTicketValidator : ITicketValidator
{
    /// <inheritdoc />
    public ValueTask<TicketValidationResult> ValidateAsync(
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken) =>
        new(TicketValidationResult.Accept(ReadOnlyMemory<byte>.Empty));
}
