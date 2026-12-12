using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Системные часы: монотонное время с разрешением в миллисекунду и ожидание через Task.Delay.
/// </summary>
public sealed class SystemProtocolClock : IProtocolClock
{
    /// <inheritdoc />
    public TimeSpan Now => TimeSpan.FromMilliseconds(Environment.TickCount64);

    /// <inheritdoc />
    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) => Task.Delay(delay, cancellationToken);
}
