namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Пустые списки друзей на сервере аккаунтов консоли: списки друзей, заявок и связи.
/// Конверт как у настоящего сервера. Друзья RunX появятся на этапе игровых сессий.
/// </summary>
public static class BaasFriendLists
{
    /// <summary>Число элементов на странице в ответах списков.</summary>
    public const int ItemsPerPage = 100;

    /// <summary>Собирает пустой список в конверте.</summary>
    public static IReadOnlyDictionary<string, object> Empty() =>
        new Dictionary<string, object>
        {
            ["count"] = 0,
            ["etag"] = string.Empty,
            ["items"] = Array.Empty<object>(),
            ["itemsPerPage"] = ItemsPerPage,
        };

    /// <summary>Собирает пустой список приглашений на сервере приглашений друзей.</summary>
    public static IReadOnlyDictionary<string, object> NoInvitations() =>
        new Dictionary<string, object>
        {
            ["invitations"] = Array.Empty<object>(),
        };

    /// <summary>Собирает связь пользователя с другим пользователем: не друзья.</summary>
    /// <param name="userId">Идентификатор пользователя из пути.</param>
    /// <param name="targetUserId">Идентификатор второго пользователя из пути.</param>
    /// <param name="target">Объект второго пользователя или null.</param>
    public static IReadOnlyDictionary<string, object> Relationship(string userId, string targetUserId, object? target) =>
        new Dictionary<string, object>
        {
            ["userId"] = userId,
            ["targetUserId"] = targetUserId,
            ["isFriend"] = false,
            ["isFavoriteFriend"] = false,
            ["isBlocking"] = false,
            ["sentFriendRequestIds"] = Array.Empty<string>(),
            ["targetUser"] = target is null ? new Dictionary<string, object>() : target,
        };
}
