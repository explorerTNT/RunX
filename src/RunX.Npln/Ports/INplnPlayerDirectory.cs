using RunX.Npln.Domain;

namespace RunX.Npln.Ports;

/// <summary>Справочник игроков: внешний идентификатор профиля консоли и игрок NPLN.</summary>
public interface INplnPlayerDirectory
{
    /// <summary>Ищет игрока по внешнему идентификатору из токена. null, если профиль не привязан к аккаунту RunX.</summary>
    Task<NplnPlayer?> FindByExternalIdAsync(string externalId, CancellationToken cancellationToken);

    /// <summary>Ищет игрока по имени пользователя тенанта.</summary>
    Task<NplnPlayer?> FindByUserNameAsync(string userName, CancellationToken cancellationToken);

    /// <summary>Список друзей игрока. Пока у RunX нет графа друзей для консоли, список пуст.</summary>
    Task<IReadOnlyList<NplnPlayer>> ListFriendsAsync(string userName, CancellationToken cancellationToken);
}
