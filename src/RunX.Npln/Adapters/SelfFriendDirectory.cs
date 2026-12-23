using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;


/// <summary>
/// Справочник игроков, который не отдаёт пустой список друзей: игроку без друзей
/// возвращается единственная запись, он сам. Основание: пустой ответ подписки на друзей
/// измеренно роняет разборщик площадки игры (2162-0001), а настоящий сервер новому аккаунту
/// отвечает непустой структурой около 99 байт. Это допущение до проверки на консоли:
/// выключается настройкой Npln:SelfFriendWhenAlone.
/// </summary>
public sealed class SelfFriendDirectory(INplnPlayerDirectory inner, INplnUserRegistry registry) : INplnPlayerDirectory
{
    public Task<NplnPlayer?> FindByExternalIdAsync(string externalId, CancellationToken cancellationToken) =>
        inner.FindByExternalIdAsync(externalId, cancellationToken);

    public Task<NplnPlayer?> FindByUserNameAsync(string userName, CancellationToken cancellationToken) =>
        inner.FindByUserNameAsync(userName, cancellationToken);

    public async Task<IReadOnlyList<NplnPlayer>> ListFriendsAsync(string userName, CancellationToken cancellationToken)
    {
        var friends = await inner.ListFriendsAsync(userName, cancellationToken).ConfigureAwait(false);
        if (friends.Count > 0)
        {
            return friends;
        }

        var self = registry.FindByUserName(userName);
        return self is null ? friends : [self];
    }
}
