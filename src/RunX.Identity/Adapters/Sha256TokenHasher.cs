using System.Security.Cryptography;
using System.Text;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.Identity.Adapters;

/// <summary>
/// Хеш токена доступа: SHA-256 от строки токена в UTF-8, в виде шестнадцатеричной строки.
/// На сервере хранится только хеш, поиск сессии идёт по нему.
/// </summary>
public sealed class Sha256TokenHasher : ITokenHasher
{
    /// <inheritdoc />
    public ValueTask<string> HashAsync(AccessToken token, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(token);
        cancellationToken.ThrowIfCancellationRequested();

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token.Value));
        return new ValueTask<string>(Convert.ToHexString(hash).ToLowerInvariant());
    }
}
