using System.Text;
using System.Buffers.Binary;
using RunX.ConsoleServices.Ports;

namespace RunX.Npln.Domain.Content;

/// <summary>
/// Короткие коды записей игрока. Все выводятся из хеша и потому устойчивы: документ всегда получает
/// тот же код, и код переживает перезапуск сервера. В алфавите кодов нет I и O, чтобы код нельзя было
/// прочесть двояко.
/// </summary>
public sealed class NplnShortCodes(IConsoleDigest digest)
{
    private const string Unambiguous = "0123456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const int CodeLength = 16;

    /// <summary>Код сценария Salmon Run: 16 знаков из хеша пути документа.</summary>
    public string Scenario(string path) => Spell(digest.Sha256(Encoding.UTF8.GetBytes("runx:npln:scenario:" + path)), 0, CodeLength);

    /// <summary>Код повтора битвы: 16 знаков, первый всегда R, как их вводит игрок.</summary>
    public string Replay(string path) => "R" + Spell(digest.Sha256(Encoding.UTF8.GetBytes("runx:npln:replay:" + path)), 1, CodeLength - 1);

    /// <summary>Короткое имя документа: 16 знаков из хеша пути.</summary>
    public string Alias(string path) => Spell(digest.Sha256(Encoding.UTF8.GetBytes("runx:npln:alias:" + path)), 0, CodeLength);

    /// <summary>Идентификатор тега отряда: хеш расписания, правила и отсортированного состава.</summary>
    public string Tag(string leagueSchedule, int gameRule, IReadOnlyList<string> users)
    {
        var key = leagueSchedule + "|" + gameRule.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + string.Join(",", users);
        return "tag-" + Convert.ToHexStringLower(digest.Sha256(Encoding.UTF8.GetBytes("runx:npln:tag:" + key))[..8]);
    }

    /// <summary>Четырёхзначный идентификатор игрока в сохранении: устойчиво выводится из имени игрока.</summary>
    public string NameTag(string userName) =>
        (BinaryPrimitives.ReadUInt32BigEndian(digest.Sha256(Encoding.UTF8.GetBytes("runx:npln:name:" + userName))[..4]) % 10000).ToString("0000", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Код повтора в том виде, в каком его ввёл игрок: последний сегмент имени, большими буквами, без дефисов.</summary>
    public static string NormalizeReplay(string? name) => NplnNames.LastSegment((name ?? string.Empty).Trim().ToUpperInvariant()).Replace("-", string.Empty, StringComparison.Ordinal);

    /// <summary>Код из имени ресурса: последний сегмент без пробелов, большими буквами.</summary>
    public static string Normalize(string? name) => NplnNames.LastSegment((name ?? string.Empty).Trim()).ToUpperInvariant();

    private static string Spell(byte[] sum, int skip, int length)
    {
        var chars = new char[length];
        for (var index = 0; index < length; index++)
        {
            chars[index] = Unambiguous[sum[skip + index] % Unambiguous.Length];
        }

        return new string(chars);
    }
}
