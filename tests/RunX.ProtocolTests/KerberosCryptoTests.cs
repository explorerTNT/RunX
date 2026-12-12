using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки криптографии билетов через порт: вывод ключа по обеим схемам и шифрование
/// RC4 с контрольной суммой HMAC-MD5. Ожидания считаются независимо по формулам.
/// </summary>
public class KerberosCryptoTests
{
    private const ulong Pid = 42;

    private static readonly byte[] Password = Encoding.UTF8.GetBytes("runx-test-password");

    private static readonly byte[] Data = Encoding.UTF8.GetBytes("ticket payload");

    private static IKerberosCrypto Crypto => new KerberosCrypto();

    [Fact]
    public void DeriveKey_New_MatchesFormula()
    {
#pragma warning disable CA5351
        // Новая схема: md5(пароль), затем PID как u64 little-endian, снова md5.
        var digest = MD5.HashData(Password);
        var withPid = new byte[digest.Length + sizeof(ulong)];
        digest.CopyTo(withPid, 0);
        BinaryPrimitives.WriteUInt64LittleEndian(withPid.AsSpan(digest.Length), Pid);

        Assert.Equal(MD5.HashData(withPid), Crypto.DeriveKey(Password, Pid, KeyDerivationKind.New));
#pragma warning restore CA5351
    }

    [Theory]
    [InlineData(0u, 65000)]
    [InlineData(1023u, 66023)]
    [InlineData(1024u, 65000)]
    [InlineData(2049u, 65001)]
    public void DeriveKey_Old_MatchesRoundsOfMd5(ulong pid, int rounds)
    {
#pragma warning disable CA5351
        // Старая схема: md5(пароль) повторяется 65000 + pid % 1024 раз.
        var expected = Password.ToArray();
        for (var round = 0; round < rounds; round++)
        {
            expected = MD5.HashData(expected);
        }

        Assert.Equal(expected, Crypto.DeriveKey(Password, pid, KeyDerivationKind.Old));
#pragma warning restore CA5351
    }

    [Fact]
    public void DeriveKey_IsDeterministicAndDependsOnInputs()
    {
        var key = Crypto.DeriveKey(Password, Pid, KeyDerivationKind.New);

        Assert.Equal(16, key.Length);
        Assert.Equal(key, Crypto.DeriveKey(Password, Pid, KeyDerivationKind.New));
        Assert.NotEqual(key, Crypto.DeriveKey(Password, Pid + 1, KeyDerivationKind.New));
        Assert.NotEqual(key, Crypto.DeriveKey([.. Password, (byte)'!'], Pid, KeyDerivationKind.New));
        Assert.NotEqual(key, Crypto.DeriveKey(Password, Pid, KeyDerivationKind.Old));
    }

    [Fact]
    public void Encrypt_AppendsChecksumOfCipherText()
    {
        var key = Crypto.DeriveKey(Password, Pid, KeyDerivationKind.New);

        var encrypted = Crypto.Encrypt(key, Data);

#pragma warning disable CA5351
        // Контрольная сумма считается от шифротекста тем же ключом.
        Assert.Equal(Data.Length + KerberosCrypto.ChecksumSize, encrypted.Length);
        Assert.Equal(HMACMD5.HashData(key, encrypted.AsSpan(0, Data.Length)), encrypted[Data.Length..]);
#pragma warning restore CA5351
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(32)]
    public void EncryptThenDecrypt_RoundTrips(int length)
    {
        var key = Crypto.DeriveKey(Password, Pid, KeyDerivationKind.New);
        var data = new byte[length];
        for (var index = 0; index < data.Length; index++)
        {
            data[index] = (byte)(index * 7 + 3);
        }

        var encrypted = Crypto.Encrypt(key, data);

        Assert.True(Crypto.TryDecrypt(key, encrypted, out var decrypted));
        Assert.Equal(data, decrypted);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void TryDecrypt_TamperedCipherText_ReturnsFalse(int offset)
    {
        var key = Crypto.DeriveKey(Password, Pid, KeyDerivationKind.New);
        var encrypted = Crypto.Encrypt(key, Data);
        encrypted[offset] ^= 0xFF;

        Assert.False(Crypto.TryDecrypt(key, encrypted, out var decrypted));
        Assert.Empty(decrypted);
    }

    [Fact]
    public void TryDecrypt_TamperedChecksum_ReturnsFalse()
    {
        var key = Crypto.DeriveKey(Password, Pid, KeyDerivationKind.New);
        var encrypted = Crypto.Encrypt(key, Data);
        encrypted[^1] ^= 0x01;

        Assert.False(Crypto.TryDecrypt(key, encrypted, out var decrypted));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    public void TryDecrypt_BufferShorterThanChecksum_ReturnsFalse(int length)
    {
        var key = Crypto.DeriveKey(Password, Pid, KeyDerivationKind.New);

        Assert.False(Crypto.TryDecrypt(key, new byte[length], out var decrypted));
        Assert.Empty(decrypted);
    }

    [Fact]
    public void TryDecrypt_WrongKey_ReturnsFalse()
    {
        var encrypted = Crypto.Encrypt(Crypto.DeriveKey(Password, Pid, KeyDerivationKind.New), Data);

        Assert.False(Crypto.TryDecrypt(Crypto.DeriveKey(Password, Pid + 1, KeyDerivationKind.New), encrypted, out _));
    }

    [Fact]
    public void EmptyKey_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => Crypto.Encrypt([], Data));
        Assert.False(Crypto.TryDecrypt([], new byte[16], out var decrypted));
        Assert.Empty(decrypted);
    }

    [Fact]
    public void DeriveTicketKey_MatchesFormula()
    {
        var secureKey = Crypto.DeriveKey(Password, Pid, KeyDerivationKind.New);
        var ticketKey = new byte[16];

        var derived = Crypto.DeriveTicketKey(secureKey, ticketKey);

#pragma warning disable CA5351
        // Ключ билета версии 1: md5(ключ защищённой точки || ключ билета).
        Assert.Equal(MD5.HashData([.. secureKey, .. ticketKey]), derived);
#pragma warning restore CA5351
    }
}
