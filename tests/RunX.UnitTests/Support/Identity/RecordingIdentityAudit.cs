using RunX.Identity.Ports;

namespace RunX.UnitTests.Support.Identity;

/// <summary>
/// Аудит, который запоминает события в порядке поступления.
/// </summary>
internal sealed class RecordingIdentityAudit : IIdentityAudit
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
