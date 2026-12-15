namespace RunX.Devices.Domain;

/// <summary>
/// Заключение адаптера <see cref="Ports.IDeviceKeyVerifier"/> о байтах открытого ключа.
/// Домен сам ключ не разбира: он хранит байты и результат проверки.
/// </summary>
public enum DeviceKeyCheck
{
    /// <summary>Ключ не является ECDSA P-256 в канонической записи SubjectPublicKeyInfo DER: не принят.</summary>
    Unsupported = 0,

    /// <summary>Адаптер подтвердил: ECDSA на кривой P-256.</summary>
    EcdsaP256 = 1,
}
