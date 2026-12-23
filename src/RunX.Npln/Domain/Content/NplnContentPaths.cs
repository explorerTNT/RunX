using System.Globalization;

namespace RunX.Npln.Domain.Content;

/// <summary>
/// Пути документов игрока под documents, которые службы записей создают и ищут сами. Игра читает
/// те же документы через ugcstore, поэтому пути обязаны совпадать с её собственными.
/// </summary>
public static class NplnContentPaths
{
    /// <summary>Записи GameRecord: services/GameRecord/users/{user}/…</summary>
    public const string Records = "services/GameRecord/users/";

    /// <summary>Снимки профиля для жалобы: services/toyohr/interfaces/userscreening/users/{user}/…</summary>
    public const string Screenings = "services/toyohr/interfaces/userscreening/users/";

    /// <summary>Шкафчики площади: services/toyohr/interfaces/locker/lockerPosts/{uuid}</summary>
    public const string LockerPosts = "services/toyohr/interfaces/locker/lockerPosts/";

    /// <summary>Фотографии шкафчиков: services/toyohr/interfaces/locker/photoPosts/{uuid}</summary>
    public const string LockerPhotos = "services/toyohr/interfaces/locker/photoPosts/";

    /// <summary>Колоды Tableturf: services/toyohr/interfaces/canola/deckPosts/{uuid}</summary>
    public const string DeckPosts = "services/toyohr/interfaces/canola/deckPosts/";

    /// <summary>Рисунки площади: services/toyohr/interfaces/canola/picturePosts/{uuid}</summary>
    public const string PicturePosts = "services/toyohr/interfaces/canola/picturePosts/";

    private const int UuidLength = 36;

    /// <summary>Атрибуты игрока режимов противника: VsUserAttribute/Data.</summary>
    public static string VersusAttribute(string userName) => Records + userName + "/VsUserAttribute/Data";

    /// <summary>Атрибуты игрока Salmon Run: CoopUserAttribute/Data.</summary>
    public static string CoopAttribute(string userName) => Records + userName + "/CoopUserAttribute/Data";

    public static string BankaraChallenge(string userName, string id) => Records + userName + "/BankaraChallenges/" + id;

    public static string FestPowerMeasurement(string userName, string id) => Records + userName + "/FestPowerMeasurements/" + id;

    public static string BankaraPowerMeasurement(string userName, string id) => Records + userName + "/BankaraPowerMeasurements/" + id;

    public static string LeaguePowerMeasurement(string userName, string id) => Records + userName + "/LeaguePowerMeasurements/" + id;

    public static string WeaponPowerMeasurement(string userName, int weaponId) => Records + userName + "/WeaponPowerMeasurement/" + weaponId.ToString(CultureInfo.InvariantCulture);

    /// <summary>Вид публикации площади по пути: шкафчик, фотография, рисунок или колода.</summary>
    public static NplnPlazaKind? PlazaKind(string path)
    {
        if (IsPost(path, LockerPosts))
        {
            return NplnPlazaKind.Locker;
        }

        if (IsPost(path, LockerPhotos))
        {
            return NplnPlazaKind.LockerPhoto;
        }

        if (IsPost(path, DeckPosts))
        {
            return NplnPlazaKind.Deck;
        }

        return IsPost(path, PicturePosts) ? NplnPlazaKind.Drawing : null;
    }

    /// <summary>Публикация площади: документ одной из коллекций с идентификатором UUID вместо игрока.</summary>
    public static bool IsPlazaPost(string path) => PlazaKind(path) is not null;

    private static bool IsPost(string path, string collection) =>
        path.StartsWith(collection, StringComparison.Ordinal) && IsUuid(path[collection.Length..]);

    private static bool IsUuid(string value)
    {
        if (value.Length != UuidLength)
        {
            return false;
        }

        for (var index = 0; index < value.Length; index++)
        {
            var symbol = value[index];
            var dash = index is 8 or 13 or 18 or 23;
            if (dash ? symbol != '-' : symbol is not (>= '0' and <= '9' or >= 'a' and <= 'f'))
            {
                return false;
            }
        }

        return true;
    }
}
