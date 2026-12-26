using RunX.ConsoleServices.Domain;
using RunX.ConsoleServices.Ports;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Игрок NPLN это профиль консоли, привязанный к аккаунту RunX. Внешний идентификатор токена игры
/// совпадает с идентификатором пользователя сервера аккаунтов для консоли, поэтому справочник
/// читается прямо из хранилища этого сервера. Непривязанный профиль игроком не становится.
/// Каждый успешный поиск профиля по проверенному токену (вход в тенант, обновление токена)
/// отмечается в записи профиля как обращение консоли, пока отметка устарела.
/// </summary>
public sealed class RunXPlayerDirectory(IBaasAccountStore accounts, IConsoleDigest digest, TimeProvider clock) : INplnPlayerDirectory
{
    private const string DefaultNickname = "Player";

    public async Task<NplnPlayer?> FindByExternalIdAsync(string externalId, CancellationToken cancellationToken)
    {
        var user = await accounts.FindUserAsync(externalId, cancellationToken).ConfigureAwait(false);
        if (user?.IsLinked != true)
        {
            return null;
        }

        var touched = user.Touch(clock.GetUtcNow());
        if (!ReferenceEquals(touched, user))
        {
            await accounts.SaveUserAsync(touched, cancellationToken).ConfigureAwait(false);
        }

        var userName = NplnNames.UserId(externalId, digest);
        return new NplnPlayer(userName, NplnNames.AccountId(userName), externalId, user.AttributeString("nickname") ?? DefaultNickname);
    }

    /// <summary>
    /// Обратного поиска нет: идентификатор пользователя выводится из аккаунта RunX односторонним хешем,
    /// и восстановить его по имени нельзя. Игроки, входившие в тенант, известны реестру игроков.
    /// </summary>
    public Task<NplnPlayer?> FindByUserNameAsync(string userName, CancellationToken cancellationToken) =>
        Task.FromResult<NplnPlayer?>(null);

    /// <summary>У RunX пока нет графа друзей для консоли: список друзей пуст.</summary>
    public Task<IReadOnlyList<NplnPlayer>> ListFriendsAsync(string userName, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<NplnPlayer>>([]);
}
