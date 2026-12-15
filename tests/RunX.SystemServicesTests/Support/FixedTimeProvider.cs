namespace RunX.SystemServicesTests.Support;

/// <summary>Часы, которые всегда показывают заданное время.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => now;
}
