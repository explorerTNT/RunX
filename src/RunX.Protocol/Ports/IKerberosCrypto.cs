using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Порт криптографии билетов: вывод ключа principal из пароля и PID, шифрование блоба RC4
/// с контрольной суммой HMAC-MD5 и ключ билета версии 1. Форматы билетов знает домен,
/// ему доступны только эти операции.
/// </summary>
public interface IKerberosCrypto
{
    /// <summary>Выводит ключ principal из пароля и PID заданным способом деривации.</summary>
    byte[] DeriveKey(ReadOnlySpan<byte> password, ulong pid, KeyDerivationKind derivation);

    /// <summary>Шифрует данные ключом и дописывает контрольную сумму HMAC-MD5 шифротекста.</summary>
    /// <exception cref="ArgumentException">Ключ пуст.</exception>
    byte[] Encrypt(ReadOnlySpan<byte> key, ReadOnlySpan<byte> data);

    /// <summary>
    /// Проверяет контрольную сумму и расшифровывает блоб. false, если ключ пуст, данных меньше
    /// контрольной суммы или контрольная сумма не совпала.
    /// </summary>
    bool TryDecrypt(ReadOnlySpan<byte> key, ReadOnlyMemory<byte> buffer, out byte[] data);

    /// <summary>Выводит ключ билета версии 1 из ключа защищённой точки и случайного ключа билета.</summary>
    byte[] DeriveTicketKey(ReadOnlySpan<byte> secureKey, ReadOnlySpan<byte> ticketKey);
}
