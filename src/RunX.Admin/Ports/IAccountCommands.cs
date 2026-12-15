using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>
/// Порт действий администратора над аккаунтами. Каждое действие, изменившее состояние,
/// записывается в аудит.
/// </summary>
public interface IAccountCommands
{
    /// <summary>Блокирует аккаунт и отзывает его действующие сессии и билеты.</summary>
    Task<CommandResult> BlockAsync(Guid accountId, AdminActor actor, CancellationToken cancellationToken);

    /// <summary>Снимает блокировку с аккаунта.</summary>
    Task<CommandResult> UnblockAsync(Guid accountId, AdminActor actor, CancellationToken cancellationToken);

    /// <summary>Меняет роль аккаунта.</summary>
    Task<CommandResult> ChangeRoleAsync(
        Guid accountId,
        AccountRole role,
        AdminActor actor,
        CancellationToken cancellationToken);
}
