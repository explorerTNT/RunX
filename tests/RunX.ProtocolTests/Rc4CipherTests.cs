using System.Text;
using RunX.Protocol.Adapters;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки потокового шифра RC4: алгоритм сведён с публично известным тестовым вектором
/// самого шифра (к протоколу отношения не имеет) и симметричен.
/// </summary>
public class Rc4CipherTests
{
    [Fact]
    public void Apply_MatchesKnownVector()
    {
        // Вектор алгоритма RC4: ключ «Key», открытый текст «Plaintext».
        var cipherText = Rc4Cipher.Apply(Encoding.ASCII.GetBytes("Key"), Encoding.ASCII.GetBytes("Plaintext"));

        Assert.Equal(
            new byte[] { 0xBB, 0xF3, 0x16, 0xE8, 0xD9, 0x40, 0xAF, 0x0A, 0xD3 },
            cipherText);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(255)]
    public void Apply_IsSymmetric(int length)
    {
        var key = TicketTestData.SourceKey;
        var data = new byte[length];
        for (var index = 0; index < data.Length; index++)
        {
            data[index] = (byte)(index * 7 + 3);
        }

        var cipherText = Rc4Cipher.Apply(key, data);

        Assert.Equal(data, Rc4Cipher.Apply(key, cipherText));
    }

    [Fact]
    public void Apply_DependsOnKey()
    {
        var key = TicketTestData.SourceKey.ToArray();
        var otherKey = key.ToArray();
        otherKey[0] ^= 0xFF;

        Assert.NotEqual(
            Rc4Cipher.Apply(key, TicketTestData.SessionKey),
            Rc4Cipher.Apply(otherKey, TicketTestData.SessionKey));
    }

    [Fact]
    public void Apply_EmptyKey_Throws()
    {
        Assert.Throws<ArgumentException>(() => Rc4Cipher.Apply([], TicketTestData.SessionKey));
    }

    [Fact]
    public void Apply_EmptyData_ReturnsEmpty()
    {
        Assert.Empty(Rc4Cipher.Apply(TicketTestData.SourceKey, []));
    }
}
