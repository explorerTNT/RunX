using System.Security.Cryptography;
using System.Text;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Временные учётные данные TURN по схеме coturn REST (RFC 7635): имя пользователя
/// "&lt;срок unix&gt;:&lt;игрок&gt;", пароль base64(HMAC-SHA1(секрет, имя)). Секрет общий
/// с coturn, в ответах и журнале его нет.
/// </summary>
public static class NplnTurnCredentials
{
    public static (string Username, string Password) Issue(string secret, string userName, DateTimeOffset expires)
    {
        var username = expires.ToUnixTimeSeconds() + ":" + userName;
        using var mac = new HMACSHA1(Encoding.UTF8.GetBytes(secret));
        return (username, Convert.ToBase64String(mac.ComputeHash(Encoding.UTF8.GetBytes(username))));
    }
}
