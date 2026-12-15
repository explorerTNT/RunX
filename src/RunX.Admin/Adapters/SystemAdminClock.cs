using RunX.Admin.Ports;

namespace RunX.Admin.Adapters;

/// <summary>Системные часы: календарное время UTC.</summary>
public sealed class SystemAdminClock : IAdminClock
{
    /// <inheritdoc />
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
