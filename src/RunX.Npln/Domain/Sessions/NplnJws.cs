using System.Buffers.Text;
using System.Text;
using RunX.Npln.Ports;

namespace RunX.Npln.Domain.Sessions;

/// <summary>Подпись и проверка компактного JWS вида ES256 через порт подписи каркаса.</summary>
public static class NplnJws
{
    public const string Algorithm = "ES256";

    public static string Sign(INplnTokenSigner signer, string kid, string claimsJson)
    {
        var header = System.Text.Json.JsonSerializer.Serialize(new { alg = Algorithm, kid });
        var input = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(header)) + "." + Base64Url.EncodeToString(Encoding.UTF8.GetBytes(claimsJson));
        return input + "." + Base64Url.EncodeToString(signer.Sign(Encoding.ASCII.GetBytes(input)));
    }

    /// <summary>Заявки подписанного токена. null, если подпись чужая или текст повреждён.</summary>
    public static string? Read(INplnTokenSigner signer, string? token)
    {
        var parts = (token ?? string.Empty).Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        try
        {
            var signature = Base64Url.DecodeFromChars(parts[2]);
            if (signature.Length != 64 || !signer.Verify(Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]), signature))
            {
                return null;
            }

            return Encoding.UTF8.GetString(Base64Url.DecodeFromChars(parts[1]));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
