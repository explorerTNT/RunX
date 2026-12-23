using System.Buffers.Binary;
using System.Text;
using RunX.ConsoleServices.Ports;

namespace RunX.Npln.Domain;

/// <summary>
/// Имена ресурсов NPLN и вывод идентификаторов игры из внешнего идентификатора профиля консоли.
/// Игра разбирает имена ресурсов и аварийно завершается, если имя не разобралось,
/// поэтому все имена собираются только здесь, одной формой.
/// </summary>
public static class NplnNames
{
    private const string UserAlphabet = "abcdefghijklmnopqrstuvwxyz234567";
    private const string UserPrefix = "npln-user:";
    private const string ShortIdPrefix = "npln-short-id:";

    /// <summary>Псевдоним, которым игра называет собственный тенант в запросах.</summary>
    public const string CurrentTenant = "tenants/current";

    /// <summary>Последний сегмент имени ресурса.</summary>
    public static string LastSegment(string name)
    {
        var index = name.LastIndexOf('/');
        return index >= 0 ? name[(index + 1)..] : name;
    }

    /// <summary>Имя ресурса тенанта: пустое значение и псевдоним заменяются настоящим тенантом.</summary>
    public static string ResolveTenant(string? requested, NplnTenant tenant) =>
        string.IsNullOrEmpty(requested) || requested == CurrentTenant || requested == "current"
            ? tenant.ResourceName
            : requested;

    /// <summary>Проверяет, что имя ресурса принадлежит тенанту.</summary>
    public static bool IsTenant(string? resource, NplnTenant tenant) => resource == tenant.ResourceName;

    /// <summary>Имя пользователя внутри тенанта: 20 знаков нижнего base32 из хеша внешнего идентификатора.</summary>
    public static string UserId(string externalId, IConsoleDigest digest) =>
        "u-" + Base32Lower(digest.Sha256(Encoding.UTF8.GetBytes(UserPrefix + externalId)).AsSpan(0, 12));

    /// <summary>Имя аккаунта: та же форма, что в настоящих ответах, с префиксом a-.</summary>
    public static string AccountId(string userName)
    {
        var body = userName.StartsWith("u-", StringComparison.Ordinal) ? userName[2..] : userName;
        return body.Length > 1 ? "a-a" + body[1..] : "a-runx";
    }

    /// <summary>Короткий идентификатор пользователя: положительное целое из хеша имени.</summary>
    public static long ShortId(string userName, IConsoleDigest digest)
    {
        var sum = digest.Sha256(Encoding.UTF8.GetBytes(ShortIdPrefix + userName));
        var value = BinaryPrimitives.ReadUInt64BigEndian(sum.AsSpan(0, 8)) & 0x7FFFFFFFFFFFFFFFUL;
        return value == 0 ? 1 : (long)value;
    }

    private static string Base32Lower(ReadOnlySpan<byte> bytes)
    {
        var chars = new char[(bytes.Length * 8 + 4) / 5];
        var buffer = 0;
        var bits = 0;
        var position = 0;
        foreach (var value in bytes)
        {
            buffer = (buffer << 8) | value;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                chars[position++] = UserAlphabet[(buffer >> bits) & 31];
            }
        }

        if (bits > 0)
        {
            chars[position++] = UserAlphabet[(buffer << (5 - bits)) & 31];
        }

        return new string(chars);
    }
}
