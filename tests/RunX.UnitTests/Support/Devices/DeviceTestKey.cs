using System.Security.Cryptography;
using RunX.Devices.Domain;

namespace RunX.UnitTests.Support.Devices;

/// <summary>
/// Синтетическая пара ключей для теста: открытый ключ в кодировке SubjectPublicKeyInfo DER
/// и подпись закрытым ключом. Закрытый ключ генерируется в тесте и никуда не вшивается.
/// </summary>
internal sealed class DeviceTestKey : IDisposable
{
    private readonly ECDsa _ecdsa;

    private DeviceTestKey(ECDsa ecdsa)
    {
        _ecdsa = ecdsa;
        PublicKeySpki = ecdsa.ExportSubjectPublicKeyInfo();
    }

    /// <summary>Открытый ключ в кодировке SubjectPublicKeyInfo DER.</summary>
    public byte[] PublicKeySpki { get; }

    /// <summary>Создаёт пару на кривой P-256: единственная кривая, которую принимает модуль.</summary>
    public static DeviceTestKey CreateP256() => Create(ECCurve.NamedCurves.nistP256);

    /// <summary>Создаёт пару на заданной кривой: для проверок, что другие кривые отклоняются.</summary>
    public static DeviceTestKey Create(ECCurve curve) => new(ECDsa.Create(curve));

    /// <summary>Подписывает данные в DER по SHA-256, как устройство подписывает сообщение входа.</summary>
    /// <remarks>
    /// Формат задаётся явно: на macOS перегрузка без формата подписывает в IEEE P1363 (64 байта),
    /// а сервер принимает только DER. Модуль консоли обязан подписывать в DER так же явно.
    /// </remarks>
    public byte[] Sign(ReadOnlySpan<byte> data) =>
        _ecdsa.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);

    /// <summary>Подписывает данные в заданной форме: для проверок, что записи не в DER отклоняются.</summary>
    public byte[] Sign(ReadOnlySpan<byte> data, DSASignatureFormat format) =>
        _ecdsa.SignData(data, HashAlgorithmName.SHA256, format);

    /// <summary>Подписывает сообщение входа для вызова: префикс, затем байты вызова.</summary>
    public byte[] SignIn(DeviceChallenge challenge) => Sign(DeviceSignInMessage.Build(challenge.Nonce));

    /// <inheritdoc />
    public void Dispose() => _ecdsa.Dispose();
}
