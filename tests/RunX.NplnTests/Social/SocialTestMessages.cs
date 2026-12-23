using System.Text.RegularExpressions;
using Google.Protobuf;
using Nn.Npln.Common;
using Nn.Npln.Friends.V1;

namespace RunX.NplnTests.Social;

/// <summary>Сообщения, которые игра отправляет службам присутствия, и разбор её маркеров.</summary>
internal static class SocialTestMessages
{
    private static readonly Regex CursorPattern = new("""^\{"v":1,"t":"(\d+)-(\d+)"\}$""", RegexOptions.Compiled);

    /// <summary>Байты сообщения: ими проверяется контракт, измеренный на настоящей консоли.</summary>
    public static string Hex(IMessage message) => Convert.ToHexString(message.ToByteArray()).ToLowerInvariant();

    /// <summary>Частичное обновление присутствия: клиент отправляет строковые атрибуты.</summary>
    public static KeepAliveRequest PresenceUpdate(params (string Key, string Value)[] attributes)
    {
        var presence = new Presence();
        foreach (var (key, value) in attributes)
        {
            presence.Attributes[key] = new Value { StringValue = value };
        }

        return new KeepAliveRequest { UpdatePresence = new KeepAliveRequest.Types.UpdatePresence { Presence = presence } };
    }

    /// <summary>Маркер вида {"v":1,"t":"<мс>-<n>"}: время и счётчик.</summary>
    public static (long Milliseconds, int Sequence) Cursor(string token)
    {
        var match = CursorPattern.Match(token);
        Assert.True(match.Success, "маркер возобновления не того вида");
        return (long.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), int.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture));
    }

    public static void AssertLater((long Milliseconds, int Sequence) earlier, (long Milliseconds, int Sequence) later) =>
        Assert.True(later.Milliseconds > earlier.Milliseconds || (later.Milliseconds == earlier.Milliseconds && later.Sequence > earlier.Sequence), "маркер не возрастает");
}
