using System.Buffers.Binary;
using System.Security.Cryptography;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Криптография билетов на MD5, HMAC-MD5 и RC4: вывод ключа principal из пароля и PID,
/// шифрование блоба с контрольной суммой и ключ билета версии 1.
/// </summary>
/// <remarks>
/// Шифрование: RC4(ключ, данные), затем HMAC-MD5(ключ, шифротекст). Расшифровка сначала
/// сверяет контрольную сумму за постоянное время и только потом расшифровывает.
/// MD5, HMAC-MD5 и RC4 криптографически нестойки и применяются исключительно для совместимости
/// с протоколом, а не для защиты данных: клиент вычисляет всё теми же алгоритмами,
/// и заменить их нельзя. Предупреждение анализатора о слабом алгоритме отключено намеренно
/// и только для этого класса. Методы чистые и потокобезопасные.
/// </remarks>
public sealed class KerberosCrypto : IKerberosCrypto
{
    /// <summary>Длина контрольной суммы HMAC-MD5 в байтах.</summary>
    public const int ChecksumSize = 16;

    private const int OldDerivationBaseRounds = 65000;

    private const ulong OldDerivationPidModulus = 1024;

#pragma warning disable CA5351 // MD5, HMAC-MD5 и RC4 нужны только для совместимости с протоколом, см. remarks.

    /// <inheritdoc />
    public byte[] DeriveKey(ReadOnlySpan<byte> password, ulong pid, KeyDerivationKind derivation)
    {
        if (derivation != KeyDerivationKind.New)
        {
            return DeriveKeyOld(password, pid);
        }

        var digest = MD5.HashData(password);
        var withPid = new byte[digest.Length + sizeof(ulong)];
        digest.CopyTo(withPid, 0);
        BinaryPrimitives.WriteUInt64LittleEndian(withPid.AsSpan(digest.Length), pid);
        return MD5.HashData(withPid);
    }

    /// <inheritdoc />
    public byte[] Encrypt(ReadOnlySpan<byte> key, ReadOnlySpan<byte> data)
    {
        var cipherText = Rc4Cipher.Apply(key, data);
        var checksum = HMACMD5.HashData(key, cipherText);

        var result = new byte[cipherText.Length + checksum.Length];
        cipherText.CopyTo(result, 0);
        checksum.CopyTo(result, cipherText.Length);
        return result;
    }

    /// <inheritdoc />
    public bool TryDecrypt(ReadOnlySpan<byte> key, ReadOnlyMemory<byte> buffer, out byte[] data)
    {
        if (key.IsEmpty || buffer.Length < ChecksumSize)
        {
            data = [];
            return false;
        }

        var cipherText = buffer[..^ChecksumSize];
        var expected = HMACMD5.HashData(key, cipherText.Span);
        if (!CryptographicOperations.FixedTimeEquals(expected, buffer[^ChecksumSize..].Span))
        {
            data = [];
            return false;
        }

        data = Rc4Cipher.Apply(key, cipherText.Span);
        return true;
    }

    /// <inheritdoc />
    public byte[] DeriveTicketKey(ReadOnlySpan<byte> secureKey, ReadOnlySpan<byte> ticketKey)
    {
        var combined = new byte[secureKey.Length + ticketKey.Length];
        secureKey.CopyTo(combined);
        ticketKey.CopyTo(combined.AsSpan(secureKey.Length));
        return MD5.HashData(combined);
    }

    // Старая деривация: MD5 от пароля повторяется (65000 + pid % 1024) раз.
    private static byte[] DeriveKeyOld(ReadOnlySpan<byte> password, ulong pid)
    {
        var rounds = OldDerivationBaseRounds + (int)(pid % OldDerivationPidModulus);
        var key = password.ToArray();
        for (var round = 0; round < rounds; round++)
        {
            key = MD5.HashData(key);
        }

        return key;
    }
#pragma warning restore CA5351
}
