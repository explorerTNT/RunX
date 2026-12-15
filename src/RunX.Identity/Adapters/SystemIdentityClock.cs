using RunX.Identity.Ports;

namespace RunX.Identity.Adapters;

/// <summary>
/// Системные часы: текущее время UTC. В тестах заменяется управляемыми часами.
/// </summary>
public sealed class SystemIdentityClock : IIdentityClock
{
    /// <inheritdoc />
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
