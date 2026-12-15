using System.Security.Cryptography;
using RunX.Devices.Domain;
using RunX.Devices.Ports;

namespace RunX.Devices.Adapters;

/// <summary>
/// Проверка ключа и подписи устройства средствами стандартной библиотеки
/// (<see cref="ECDsa"/>). Самодельной криптографии нет: адаптер импортирует открытый ключ
/// из кодировки SubjectPublicKeyInfo и проверяет подпись ECDSA P-256 в DER по SHA-256.
/// </summary>
/// <remarks>
/// Принимается только каноническая запись DER с именованной кривой P-256: повторный экспорт
/// импортированного ключа обязан совпасть с входом. Иначе один и тот же ключ можно записать
/// разными байтами (например, сжатой точкой или явными параметрами кривой) и обойти
/// уникальность ключа. Ключ не секрет, поэтому байты сравниваются обычным образом.
/// </remarks>
public sealed class EcdsaDeviceKeyVerifier : IDeviceKeyVerifier
{
    /// <summary>Идентификатор кривой P-256 (secp256r1, prime256v1).</summary>
    public const string P256CurveOid = "1.2.840.10045.3.1.7";

    /// <summary>Размер ключа P-256 в битах.</summary>
    public const int P256KeySize = 256;

    /// <summary>Максимальная длина подписи в байтах: защита от чрезмерных данных. Подпись P-256 в DER занимает 70-72 байта.</summary>
    public const int MaxSignatureLength = 256;

    /// <inheritdoc />
    public DeviceKeyCheck Check(ReadOnlyMemory<byte> publicKeySpki)
    {
        if (publicKeySpki.Length is < 1 or > DevicePublicKey.MaxSpkiLength)
        {
            return DeviceKeyCheck.Unsupported;
        }

        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(publicKeySpki.Span, out var bytesRead);

            // Вся запись должна быть прочитана: лишние байты после ключа не допускаются.
            if (bytesRead != publicKeySpki.Length || ecdsa.KeySize != P256KeySize)
            {
                return DeviceKeyCheck.Unsupported;
            }

            // Одного размера мало: нужна именно кривая P-256, проверенная по её идентификатору.
            var curve = ecdsa.ExportParameters(includePrivateParameters: false).Curve;
            if (!curve.IsNamed || curve.Oid?.Value != P256CurveOid)
            {
                return DeviceKeyCheck.Unsupported;
            }

            var canonical = ecdsa.ExportSubjectPublicKeyInfo();
            return canonical.AsSpan().SequenceEqual(publicKeySpki.Span)
                ? DeviceKeyCheck.EcdsaP256
                : DeviceKeyCheck.Unsupported;
        }
        catch (CryptographicException)
        {
            // Библиотека не смогла разобрать запись: это отказ, а не сбой.
            return DeviceKeyCheck.Unsupported;
        }
    }

    /// <inheritdoc />
    /// <remarks>Ключ, не подтверждённый <see cref="Check"/>, не участвует в проверке.</remarks>
    public bool Verify(DevicePublicKey publicKey, ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature)
    {
        ArgumentNullException.ThrowIfNull(publicKey);
        if (!publicKey.IsEcdsaP256 || signature.Length is < 1 or > MaxSignatureLength)
        {
            return false;
        }

        var spki = publicKey.Spki.Span;
        if (spki.Length is < 1 or > DevicePublicKey.MaxSpkiLength)
        {
            return false;
        }

        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(spki, out var bytesRead);
            if (bytesRead != spki.Length || ecdsa.KeySize != P256KeySize)
            {
                return false;
            }

            // Подпись ожидается в DER: запись другой формы (например, IEEE P1363) не проходит.
            return ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        }
        catch (CryptographicException)
        {
            // Испорченная подпись или ключ дают отказ, а не исключение.
            return false;
        }
    }
}
