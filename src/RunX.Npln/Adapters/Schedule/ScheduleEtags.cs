using Google.Protobuf;
using System.Security.Cryptography;

namespace RunX.Npln.Adapters;

/// <summary>
/// Etag ответа: хеш тела без самого etag. Один и тот же запрос в один и тот же момент даёт один и тот же etag.
/// </summary>
internal static class ScheduleEtags
{
    public static string Of(IMessage message) =>
        Convert.ToHexString(SHA256.HashData(message.ToByteArray()))[..16].ToLowerInvariant();
}
