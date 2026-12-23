using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using RunX.Npln.Ports;

namespace RunX.Npln.Domain;

/// <summary>Выпуск и проверка токенов доступа NPLN: подписанный заголовок, заявки и подпись вида ES256.</summary>
public sealed class NplnTokenIssuer(INplnTokenSigner signer, TimeProvider clock)
{
    private static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

    /// <summary>Идентификатор ключа в заголовке токена. Один на всё время работы сервера.</summary>
    public string Kid { get; } = Guid.NewGuid().ToString();

    public string Sign(NplnAccessToken token)
    {
        var header = JsonSerializer.Serialize(new { alg = NplnAccessToken.Algorithm, jku = NplnAccessToken.Jku, kid = Kid });
        var signingInput = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(header)) + "." + Base64Url.EncodeToString(Encoding.UTF8.GetBytes(token.ToClaimsJson()));
        return signingInput + "." + Base64Url.EncodeToString(signer.Sign(Encoding.ASCII.GetBytes(signingInput)));
    }

    /// <summary>Проверяет подпись и срок. false, если токен чужой, просроченный или повреждён.</summary>
    public bool TryVerify(string jwt, out NplnAccessToken? token)
    {
        token = null;
        var parts = jwt.Split('.');
        if (parts.Length != 3)
        {
            return false;
        }

        try
        {
            var signature = Base64Url.DecodeFromChars(parts[2]);
            if (signature.Length != 64 || !signer.Verify(Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]), signature))
            {
                return false;
            }

            token = NplnAccessToken.FromClaimsJson(Encoding.UTF8.GetString(Base64Url.DecodeFromChars(parts[1])));
            return token is not null && token.ExpiresAtUnixSeconds > clock.GetUtcNow().ToUnixTimeSeconds() - (long)ClockSkew.TotalSeconds;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
