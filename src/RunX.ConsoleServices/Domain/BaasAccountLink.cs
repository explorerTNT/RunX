using System.Text.Json;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Привязка пользователя консоли к аккаунту RunX: постоянные связи, код друга и адреса
/// стандартного аватара. Идентификатор пользователя при этом не меняется: он задаётся
/// при создании пользователя.
/// </summary>
public static class BaasAccountLink
{
    /// <summary>Возвращает пользователя, привязанный к аккаунту.</summary>
    /// <param name="user">Пользователь консоли.</param>
    /// <param name="subject">Аккаунт RunX из токена сервера аккаунтов.</param>
    /// <param name="digest">Дайджест для кода друга.</param>
    /// <param name="now">Время привязки в UTC.</param>
    public static BaasUser Apply(BaasUser user, AccountTokenSubject subject, IConsoleDigest digest, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentNullException.ThrowIfNull(digest);

        var attributes = new Dictionary<string, JsonElement>(user.Attributes, StringComparer.Ordinal);
        if (!attributes.ContainsKey("thumbnailUrl"))
        {
            attributes["thumbnailUrl"] = JsonSerializer.SerializeToElement(ConsoleAvatar.SmallUrl);
        }

        if (!attributes.ContainsKey("thumbnail2Url"))
        {
            attributes["thumbnail2Url"] = JsonSerializer.SerializeToElement(ConsoleAvatar.LargeUrl);
        }

        return new BaasUser(
            user.Id,
            subject.AccountId,
            subject.NintendoAccountId,
            ConsoleAccountIds.FriendCode(subject.AccountId, digest),
            now,
            user.DeviceAccountIds,
            attributes,
            user.CreatedAt,
            now,
            now);
    }
}
