using System.Security.Cryptography;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Ключ ES256 для токенов доступа: эллиптическая кривая P-256, библиотека .NET. Ключ живёт в памяти процесса:
/// после перезапуска сервера игра получает новый токен при следующем входе. Подпись выдаётся сразу в виде
/// двух значений рядом, как требует JWS.
/// </summary>
public sealed class EphemeralEs256TokenSigner : INplnTokenSigner, IDisposable
{
    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public byte[] Sign(ReadOnlySpan<byte> data) => _key.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);

    public bool Verify(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature) =>
        signature.Length == 64 && _key.VerifyData(data, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);

    public void Dispose() => _key.Dispose();
}
