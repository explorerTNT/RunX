using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Общих сессий нет: служба игровых сессий NPLN в эту группу не входит, и её состав заменит эту реализацию.
/// Пока личное сообщение адресуется только себе или другу.
/// </summary>
public sealed class NoSharedSessions : INplnSessionCompanions
{
    /// <inheritdoc />
    public bool ShareSession(string firstUserName, string secondUserName) => false;
}
