using RunX.Devices.Domain;

namespace RunX.Devices.Ports;

/// <summary>
/// Порт проверки ключа и подписи устройства. Ядро не обращается к криптографии напрямую:
/// разбор ключа и проверку подписи выполняет адаптер стандартной библиотекой.
/// Принимается только ECDSA на кривой P-256.
/// </summary>
/// <remarks>
/// Методы синхронные: проверка подписи ECDSA быстрая, а сигнатура со спаном не может
/// пересечь await. Неверные байты ключа или подписи дают отказ, а не исключение.
/// </remarks>
public interface IDeviceKeyVerifier
{
    /// <summary>
    /// Разбирает байты как открытый ключ SubjectPublicKeyInfo DER и возвращает заключение:
    /// <see cref="DeviceKeyCheck.EcdsaP256"/>, только если стандартная библиотека импортировала
    /// ключ целиком, алгоритм ECDSA, кривая P-256 и запись каноническая.
    /// </summary>
    DeviceKeyCheck Check(ReadOnlyMemory<byte> publicKeySpki);

    /// <summary>
    /// Проверяет подпись ECDSA P-256 в кодировке DER по данным. Возвращает false, если подпись
    /// неверна, испорчена или ключ непригоден.
    /// </summary>
    bool Verify(DevicePublicKey publicKey, ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature);
}
