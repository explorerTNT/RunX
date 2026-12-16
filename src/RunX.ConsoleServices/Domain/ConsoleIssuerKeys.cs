using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Ключи издателей токенов. Ключ подписи у модуля один, но издателей три: dauth и aauth
/// (идентификатор самого ключа), BaaS и Accounts. Консоль кеширует наборы ключей по адресу
/// из заголовка токена и связывает идентификатор ключа с издателем, поэтому у каждого
/// издателя свой идентификатор: тот же ключ RSA публикуется под ним.
/// </summary>
public sealed class ConsoleIssuerKeys
{
    /// <summary>Издатель токенов dauth и aauth.</summary>
    public const string SigningIssuer = "signing";

    /// <summary>Издатель токенов сервера аккаунтов консоли.</summary>
    public const string BaasIssuer = "baas";

    /// <summary>Издатель токенов сервера аккаунтов.</summary>
    public const string AccountsIssuer = "accounts";

    /// <summary>Создаёт ключи издателей из ключа подписи модуля.</summary>
    public ConsoleIssuerKeys(ITokenSigner signer, IConsoleDigest digest)
    {
        ArgumentNullException.ThrowIfNull(signer);
        ArgumentNullException.ThrowIfNull(digest);

        SigningKid = signer.Kid;
        BaasKid = TokenIdentifier.Derive(digest, signer.Kid, BaasIssuer);
        AccountsKid = TokenIdentifier.Derive(digest, signer.Kid, AccountsIssuer);
        SigningKeys = JsonWebKeySet.FromSigner(signer);
        BaasKeys = JsonWebKeySet.FromSigner(signer, BaasKid);
        AccountsKeys = JsonWebKeySet.FromSigner(signer, AccountsKid);
    }

    /// <summary>Идентификатор ключа dauth и aauth.</summary>
    public string SigningKid { get; }

    /// <summary>Идентификатор ключа издателя BaaS.</summary>
    public string BaasKid { get; }

    /// <summary>Идентификатор ключа издателя Accounts.</summary>
    public string AccountsKid { get; }

    /// <summary>Набор ключей dauth и aauth.</summary>
    public JsonWebKeySet SigningKeys { get; }

    /// <summary>Набор ключей BaaS.</summary>
    public JsonWebKeySet BaasKeys { get; }

    /// <summary>Набор ключей Accounts.</summary>
    public JsonWebKeySet AccountsKeys { get; }
}
