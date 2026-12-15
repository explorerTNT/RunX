using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>
/// Порт действий администратора над сессиями и билетами: списки и отзыв.
/// </summary>
public interface ISessionCommands
{
    /// <summary>Возвращает страницу списка сессий или билетов.</summary>
    Task<Page<Session>> ListAsync(SessionKind kind, PageRequest page, CancellationToken cancellationToken);

    /// <summary>Отзывает сессию или билет. Вид определяется по самой записи.</summary>
    Task<CommandResult> RevokeAsync(Guid sessionId, AdminActor actor, CancellationToken cancellationToken);
}
