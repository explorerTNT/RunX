using System.Security.Cryptography;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Временный ключ подписи токенов: RSA 2048 создаётся при запуске и живёт до остановки
/// процесса. Только для среды разработки: после перезапуска токены и наборы ключей сменяются.
/// </summary>
public sealed class EphemeralTokenKeySource : ITokenKeySource
{
    /// <inheritdoc />
    public bool CreatedNewKey => true;

    /// <inheritdoc />
    public ITokenSigner GetSigner() => new RsaTokenSigner(RSA.Create(PemFileTokenKeySource.KeySize));
}
