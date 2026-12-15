using RunX.Identity.Ports;

namespace RunX.SecurityTests;

/// <summary>Аудит, который запоминает события.</summary>
internal sealed class IdentityRecordingAudit : IIdentityAudit
{
    private readonly List<IdentityAuditEvent> _events = [];

    /// <summary>Записанные события.</summary>
    public IReadOnlyList<IdentityAuditEvent> Events => _events;

    /// <inheritdoc />
    public ValueTask WriteAsync(IdentityAuditEvent auditEvent, CancellationToken cancellationToken)
    {
        _events.Add(auditEvent);
        return ValueTask.CompletedTask;
    }
}
