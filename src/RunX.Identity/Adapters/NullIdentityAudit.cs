using RunX.Identity.Ports;

namespace RunX.Identity.Adapters;

/// <summary>
/// Аудит, который отбрасывает все события. Подходит для тестов и для конфигураций без журнала.
/// </summary>
public sealed class NullIdentityAudit : IIdentityAudit
{
    /// <inheritdoc />
    public ValueTask WriteAsync(IdentityAuditEvent auditEvent, CancellationToken cancellationToken) =>
        ValueTask.CompletedTask;
}
