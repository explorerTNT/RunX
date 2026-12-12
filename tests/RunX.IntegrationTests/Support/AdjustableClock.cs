using RunX.Protocol.Ports;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Часы с настоящим ожиданием и сдвигаемым календарным временем: тест сдвигает время
/// вручную, чтобы проверить срок действия билета на настоящем сервере.
/// </summary>
internal sealed class AdjustableClock : IProtocolClock
{
    private TimeSpan _calendarOffset;

    /// <inheritdoc />
    public TimeSpan Now => TimeSpan.FromMilliseconds(Environment.TickCount64);

    /// <inheritdoc />
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow + _calendarOffset;

    /// <inheritdoc />
    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) =>
        Task.Delay(delay, cancellationToken);

    /// <summary>Сдвигает календарное время вперёд: дальше оно идёт от нового значения.</summary>
    public void AdvanceUtc(TimeSpan delta) => _calendarOffset += delta;
}
