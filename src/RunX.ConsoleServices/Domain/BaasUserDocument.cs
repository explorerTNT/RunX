using System.Text.Json;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Объект пользователя в ответах BaaS. Поля перечислены явно, как у настоящего сервера:
/// консоль считает отсутствие поля ошибкой связи. Полей <c>presence</c> и <c>summary</c>
/// нет намеренно: консоль отклоняет ответ входа с ними.
/// </summary>
public static class BaasUserDocument
{
    /// <summary>Дата рождения по умолчанию для нового пользователя.</summary>
    public const string DefaultBirthday = "0000-00-00";

    /// <summary>Имена блоков в <c>extras</c>: кто видит сведения.</summary>
    public static readonly string[] ExtrasScopes = ["self", "favoriteFriends", "friends", "foaf", "everyone"];

    /// <summary>
    /// Собирает объект пользователя.
    /// </summary>
    /// <param name="user">Пользователь.</param>
    /// <param name="nickname">Ник для показа: у привязанного пользователя ник аккаунта RunX.</param>
    /// <param name="deviceAccountPassword">Пароль нового аккаунта устройства: показывается один раз при создании.</param>
    public static IReadOnlyDictionary<string, object> From(BaasUser user, string nickname, string? deviceAccountPassword = null)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(nickname);

        var created = user.CreatedAt.ToUnixTimeSeconds();
        var updated = user.UpdatedAt.ToUnixTimeSeconds();
        var thumbnail = user.AttributeString("thumbnailUrl", string.Empty);
        return new Dictionary<string, object>
        {
            ["id"] = user.Id,
            ["etag"] = user.ETag,
            ["nickname"] = nickname,
            ["nicknameUpdatedAt"] = updated,
            ["country"] = user.AttributeString("country", string.Empty),
            ["birthday"] = user.AttributeString("birthday", DefaultBirthday),
            ["thumbnailUrl"] = thumbnail,
            ["thumbnail2Url"] = user.AttributeString("thumbnail2Url", thumbnail),
            ["thumbnailUploadedAt"] = user.AttributeNumber("thumbnailUploadedAt", 0),
            ["deviceAccounts"] = user.DeviceAccountIds.Select(id => (object)DeviceAccount(id, deviceAccountPassword)).ToList(),
            ["links"] = Links(user),
            ["permissions"] = Permissions(user, created),
            ["extras"] = Extras(user),
            ["deleted"] = false,
            ["blocksUpdatedAt"] = created,
            ["friendsUpdatedAt"] = created,
            ["createdAt"] = created,
            ["updatedAt"] = updated,
        };
    }

    private static Dictionary<string, object> DeviceAccount(string id, string? password)
    {
        var account = new Dictionary<string, object> { ["id"] = id };
        if (password is not null)
        {
            account["password"] = password;
        }

        return account;
    }

    private static Dictionary<string, object> Links(BaasUser user)
    {
        var links = new Dictionary<string, object>();
        var linkedAt = user.LinkedAt.ToUnixTimeSeconds();
        if (user.NintendoAccountId is { } nintendoAccount)
        {
            links["nintendoAccount"] = new Dictionary<string, object>
            {
                ["id"] = nintendoAccount,
                ["createdAt"] = linkedAt,
                ["updatedAt"] = linkedAt,
            };
        }

        if (user.FriendCode is { } friendCode)
        {
            links["friendCode"] = new Dictionary<string, object>
            {
                ["id"] = friendCode,
                ["createdAt"] = linkedAt,
                ["updatedAt"] = linkedAt,
                ["regenerableAt"] = linkedAt,
                ["regenerable"] = false,
            };
        }

        return links;
    }

    private static Dictionary<string, object> Permissions(BaasUser user, long created) =>
        new()
        {
            ["personalAnalytics"] = user.AttributeBool(BaasUserPatch.PermissionsPrefix + "personalAnalytics", true),
            ["personalNotification"] = user.AttributeBool(BaasUserPatch.PermissionsPrefix + "personalNotification", true),
            ["friendRequestReception"] = user.AttributeBool(BaasUserPatch.PermissionsPrefix + "friendRequestReception", true),
            ["friends"] = user.AttributeString(BaasUserPatch.PermissionsPrefix + "friends", "EVERYONE"),
            ["presence"] = user.AttributeString(BaasUserPatch.PermissionsPrefix + "presence", "FRIENDS"),
            ["presenceUpdatedAt"] = created,
            ["personalAnalyticsUpdatedAt"] = created,
            ["personalNotificationUpdatedAt"] = created,
        };

    // Сведения, которые видят разные круги: self, избранное, друзья, друзья друзей, все.
    private static Dictionary<string, object> Extras(BaasUser user)
    {
        var extras = new Dictionary<string, object>();
        foreach (var scope in ExtrasScopes)
        {
            var prefix = BaasUserPatch.ExtrasPrefix + scope + "/";
            var visible = new Dictionary<string, object>();
            foreach (var pair in user.Attributes)
            {
                if (pair.Key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    visible[pair.Key[prefix.Length..]] = pair.Value;
                }
            }

            extras[scope] = visible;
        }

        return extras;
    }
}
