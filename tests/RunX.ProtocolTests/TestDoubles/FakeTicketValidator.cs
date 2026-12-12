using System.Collections.Concurrent;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestDoubles;

/// <summary>
/// Проверка билетов-заглушка: запоминает полезные нагрузки CONNECT и ведёт себя так,
/// как задано. По умолчанию билет принимается с пустым ответом.
/// </summary>
internal sealed class FakeTicketValidator : ITicketValidator
{
    private readonly ConcurrentQueue<byte[]> _payloads = new();

    /// <summary>Полезные нагрузки CONNECT, дошедшие до проверки.</summary>
    public IReadOnlyList<byte[]> Payloads => _payloads.ToArray();

    /// <summary>Поведение проверки: делегат возвращает решение или бросает исключение.</summary>
    public Func<ReadOnlyMemory<byte>, ValueTask<TicketValidationResult>>? Behavior { get; set; }

    /// <inheritdoc />
    public ValueTask<TicketValidationResult> ValidateAsync(
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken)
    {
        _payloads.Enqueue(payload.ToArray());
        return Behavior?.Invoke(payload)
            ?? new ValueTask<TicketValidationResult>(TicketValidationResult.Accept(ReadOnlyMemory<byte>.Empty));
    }
}
