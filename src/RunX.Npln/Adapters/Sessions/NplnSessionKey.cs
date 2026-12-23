using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using RunX.Npln.Domain.Sessions;
using RunX.Npln.Ports.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Ключ ES256 группы сессий: им подписаны токены сессий и токены делегирования, а его открытая
/// часть уходит игре через IssuePublicKey. Ключ живёт в памяти процесса, как и сами комнаты:
/// после перезапуска сервера игра получает новый токен при следующем входе.
/// </summary>
public sealed class NplnSessionKey : INplnSessionSigner, IDisposable
{
    private const int CoordinateSize = 32;

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public string Kid { get; } = Guid.NewGuid().ToString("N");

    public string PublicJwk { get; }

    public NplnSessionKey()
    {
        var parameters = _key.ExportParameters(false);
        PublicJwk = JsonSerializer.Serialize(new
        {
            kty = "EC",
            crv = "P-256",
            kid = Kid,
            use = "sig",
            alg = NplnJws.Algorithm,
            x = Base64Url.EncodeToString(Pad(parameters.Q.X)),
            y = Base64Url.EncodeToString(Pad(parameters.Q.Y)),
        });
    }

    public byte[] Sign(ReadOnlySpan<byte> data) =>
        _key.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);

    public bool Verify(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature) =>
        signature.Length == 64
        && _key.VerifyData(data, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);

    public void Dispose() => _key.Dispose();

    /// <summary>Координата точки в JWK всегда 32 байта: экспорт отбрасывает ведущие нули, здесь они возвращаются.</summary>
    private static byte[] Pad(byte[]? coordinate)
    {
        var padded = new byte[CoordinateSize];
        if (coordinate is { Length: > 0 })
        {
            var length = Math.Min(coordinate.Length, CoordinateSize);
            coordinate.AsSpan(coordinate.Length - length).CopyTo(padded.AsSpan(CoordinateSize - length));
        }

        return padded;
    }
}
