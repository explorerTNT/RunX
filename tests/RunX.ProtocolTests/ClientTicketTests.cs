using RunX.Protocol;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки формата билета клиента: шифрование ключом источника, раскладка открытого текста
/// и отказ при чужом ключе, порче и неверном размере ключа сессии.
/// </summary>
public class ClientTicketTests
{
    private static ClientTicket CreateTicket() => new()
    {
        SessionKey = TicketTestData.SessionKey,
        Target = TicketTestData.SecurePid,
        Internal = [0x11, 0x22, 0x33],
    };

    [Fact]
    public void EncryptDecrypt_RoundTrips()
    {
        var services = TestSupport.Services;

        var encrypted = CreateTicket().Encrypt(TicketTestData.SourceKey, services.Settings, services.Streams, services.Kerberos);

        Assert.True(ClientTicket.TryDecrypt(
            encrypted, TicketTestData.SourceKey, services.Settings, services.Streams, services.Kerberos, out var ticket));

        Assert.Equal(TicketTestData.SessionKey, ticket!.SessionKey);
        Assert.Equal(TicketTestData.SecurePid, ticket.Target);
        Assert.Equal(new byte[] { 0x11, 0x22, 0x33 }, ticket.Internal);
    }

    [Fact]
    public void Encrypt_HasLayoutOfSessionKeyTargetAndBlob()
    {
        var services = TestSupport.Services;

        var encrypted = CreateTicket().Encrypt(TicketTestData.SourceKey, services.Settings, services.Streams, services.Kerberos);

        // Открытый текст: ключ 32 байта, PID 8 байт, блоб 4 + 3 байта; плюс контрольная сумма 16 байт.
        Assert.Equal(32 + 8 + 4 + 3 + KerberosCrypto.ChecksumSize, encrypted.Length);
    }

    [Fact]
    public void Encrypt_WrongSessionKeySize_Throws()
    {
        var services = TestSupport.Services;
        var ticket = CreateTicket();
        var shortTicket = new ClientTicket
        {
            SessionKey = ticket.SessionKey[..^1],
            Target = ticket.Target,
            Internal = ticket.Internal,
        };

        Assert.Throws<ArgumentException>(
            () => shortTicket.Encrypt(TicketTestData.SourceKey, services.Settings, services.Streams, services.Kerberos));
    }

    [Fact]
    public void TryDecrypt_WrongKey_ReturnsFalse()
    {
        var services = TestSupport.Services;
        var encrypted = CreateTicket().Encrypt(TicketTestData.SourceKey, services.Settings, services.Streams, services.Kerberos);

        Assert.False(ClientTicket.TryDecrypt(
            encrypted, TicketTestData.SessionKey, services.Settings, services.Streams, services.Kerberos, out var ticket));
        Assert.Null(ticket);
    }

    [Fact]
    public void TryDecrypt_Tampered_ReturnsFalse()
    {
        var services = TestSupport.Services;
        var encrypted = CreateTicket().Encrypt(TicketTestData.SourceKey, services.Settings, services.Streams, services.Kerberos);
        encrypted[0] ^= 0x01;

        Assert.False(ClientTicket.TryDecrypt(
            encrypted, TicketTestData.SourceKey, services.Settings, services.Streams, services.Kerberos, out _));
    }

    [Fact]
    public void TryDecrypt_PlainWithTrailer_ReturnsFalse()
    {
        var services = TestSupport.Services;
        var writer = services.Streams.CreateWriter(services.Settings);
        writer.Write(TicketTestData.SessionKey);
        writer.WritePid(TicketTestData.SecurePid);
        writer.WriteBuffer([0x11, 0x22, 0x33]);
        writer.WriteU8(0xEE);
        var encrypted = services.Kerberos.Encrypt(TicketTestData.SourceKey, writer.Bytes.Span);

        Assert.False(ClientTicket.TryDecrypt(
            encrypted, TicketTestData.SourceKey, services.Settings, services.Streams, services.Kerberos, out _));
    }

    [Fact]
    public void NullArguments_Throw()
    {
        var services = TestSupport.Services;

        Assert.Throws<ArgumentNullException>(
            () => CreateTicket().Encrypt(TicketTestData.SourceKey, null!, services.Streams, services.Kerberos));
        Assert.Throws<ArgumentNullException>(
            () => ClientTicket.TryDecrypt(
                ReadOnlyMemory<byte>.Empty, TicketTestData.SourceKey, null!, services.Streams, services.Kerberos, out _));
    }
}
