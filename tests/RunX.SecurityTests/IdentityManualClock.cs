using RunX.Identity.Ports;

namespace RunX.SecurityTests;

/// <summary>Управляемые часы: время задаётся вручную.</summary>
internal sealed class IdentityManualClock : IIdentityClock
{
    /// <summary>Начальное время: синтетическая дата.</summary>
    public static readonly DateTimeOffset Start = new(2032, 5, 6, 7, 8, 9, TimeSpan.Zero);

    /// <inheritdoc />
    public DateTimeOffset UtcNow { get; set; } = Start;
}
