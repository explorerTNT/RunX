using System.Security.Cryptography;
using RunX.Devices.Domain;

namespace RunX.SecurityTests.Support.Devices;

/// <summary>
/// Синтетическая пара ключей для проверки безопасности: открытый ключ в кодировке
/// SubjectPublicKeyInfo DER и подпись закрытым ключом. Закрытый ключ генерируется в тесте.
/// </summary>
internal sealed class DevicesTestKey : IDisposable
{
    private readonly ECDsa _ecdsa;

    private DevicesTestKey(ECDsa ecdsa)
    {
        _ecdsa = ecdsa;
        PublicKeySpki = ecdsa.ExportSubjectPublicKeyInfo();
    }

    /// <summary>Открытый ключ в кодировке SubjectPublicKeyInfo DER.</summary>
    public byte[] PublicKeySpki { get; }

    /// <summary>Создаёт пару на кривой P-256.</summary>
    public static DevicesTestKey CreateP256() => Create(ECCurve.NamedCurves.nistP256);

    /// <summary>Создаёт пару на заданной кривой.</summary>
    public static DevicesTestKey Create(ECCurve curve) => new(ECDsa.Create(curve));

    /// <summary>Подписывает данные в DER по SHA-256. Формат задан явно: на macOS перегрузка без формата подписывает в IEEE P1363.</summary>
    public byte[] Sign(ReadOnlySpan<byte> data) =>
        _ecdsa.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);

    /// <summary>Подписывает данные в заданной форме.</summary>
    public byte[] Sign(ReadOnlySpan<byte> data, DSASignatureFormat format) =>
        _ecdsa.SignData(data, HashAlgorithmName.SHA256, format);

    /// <summary>Подписывает сообщение входа для вызова: префикс, затем байты вызова.</summary>
    public byte[] SignIn(DeviceChallenge challenge) => Sign(DeviceSignInMessage.Build(challenge.Nonce));

    /// <inheritdoc />
    public void Dispose() => _ecdsa.Dispose();
}
