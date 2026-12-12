using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Системные часы: монотонное время с разрешением в миллисекунду, календарное время UTC
/// и ожидание через Task.Delay.
/// </summary>
public sealed class SystemProtocolClock : IProtocolClock
{
    /// <inheritdoc />
    public TimeSpan Now => TimeSpan.FromMilliseconds(Environment.TickCount64);

    /// <inheritdoc />
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    /// <inheritdoc />
    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) => Task.Delay(delay, cancellationToken);
}
