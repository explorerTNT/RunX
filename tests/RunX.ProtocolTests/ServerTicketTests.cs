using RunX.Protocol;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки формата билета сервера: обе версии, шифрование ключом защищённой точки,
/// отказ при чужом ключе, порче и неверном размере ключа сессии.
/// </summary>
public class ServerTicketTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void EncryptDecrypt_RoundTrips(int version)
    {
        var services = TestSupport.CreateServices(TicketTestData.Settings(version));

        var blob = TicketTestData.IssueServerTicket(services);

        var ticket = ServerTicket.Decrypt(
            blob, TicketTestData.SecureKey(services), services.Settings, services.Streams, services.Kerberos, out var failure);

        Assert.Null(failure);
        Assert.NotNull(ticket);
        Assert.Equal(TicketTestData.UserPid, ticket!.Source);
        Assert.Equal(TicketTestData.SessionKey, ticket.SessionKey);
        Assert.Equal(NexDateTime.FromUniversalTime(TicketTestData.IssuedAt), ticket.Timestamp);
    }

    [Fact]
    public void Version1_WrapsBlobWithRandomTicketKey()
    {
        var services = TestSupport.CreateServices(TicketTestData.Settings(1));

        // Источник выдаёт байты с 0x40: весь первый вызов уходит на ключ билета.
        var blob = new ServerTicket
        {
            Timestamp = NexDateTime.FromUniversalTime(TicketTestData.IssuedAt),
            Source = TicketTestData.UserPid,
            SessionKey = TicketTestData.SessionKey,
        }.Encrypt(
            TicketTestData.SecureKey(services), services.Settings, services.Streams, services.Kerberos,
            new SequentialRandom(0x40));

        var reader = services.Streams.CreateReader(blob, services.Settings);
        var ticketKey = reader.ReadBuffer().ToArray();
        var encrypted = reader.ReadBuffer();

        Assert.Equal(ServerTicket.TicketKeySize, ticketKey.Length);
        Assert.Equal(
            Enumerable.Range(0x40, ServerTicket.TicketKeySize).Select(value => (byte)value).ToArray(),
            ticketKey);

        // Шифротекст на 16 байт контрольной суммы длиннее открытого текста: метка 8 + PID 8 + ключ 32.
        Assert.Equal(8 + 8 + TicketTestData.SessionKey.Length + KerberosCrypto.ChecksumSize, encrypted.Length);
    }

    [Fact]
    public void Version1_DependsOnRandomSource()
    {
        var services = TestSupport.CreateServices(TicketTestData.Settings(1));
        var first = TicketTestData.IssueServerTicket(services);
        var second = TicketTestData.IssueServerTicket(services);

        Assert.Equal(first, second);

        var other = new ServerTicket
        {
            Timestamp = NexDateTime.FromUniversalTime(TicketTestData.IssuedAt),
            Source = TicketTestData.UserPid,
            SessionKey = TicketTestData.SessionKey,
        }.Encrypt(
            TicketTestData.SecureKey(services), services.Settings, services.Streams, services.Kerberos,
            new SequentialRandom(0xA0));

        Assert.NotEqual(first, other);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Decrypt_WrongSecureKey_ReturnsChecksumFailure(int version)
    {
        var services = TestSupport.CreateServices(TicketTestData.Settings(version));
        var blob = TicketTestData.IssueServerTicket(services);

        var ticket = ServerTicket.Decrypt(
            blob, TicketTestData.SecureKey(services, TicketTestData.OtherSecurePassword), services.Settings,
            services.Streams, services.Kerberos, out var failure);

        Assert.Null(ticket);
        Assert.Equal(ServerTicket.ChecksumFailure, failure);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Decrypt_TamperedBlob_ReturnsChecksumFailure(int version)
    {
        var services = TestSupport.CreateServices(TicketTestData.Settings(version));
        var blob = TicketTestData.IssueServerTicket(services);
        blob[^1] ^= 0x80;

        var ticket = ServerTicket.Decrypt(
            blob, TicketTestData.SecureKey(services), services.Settings, services.Streams, services.Kerberos, out var failure);

        Assert.Null(ticket);
        Assert.Equal(ServerTicket.ChecksumFailure, failure);
    }

    [Fact]
    public void Decrypt_TamperedFrame_ReturnsMalformed()
    {
        var services = TestSupport.CreateServices(TicketTestData.Settings(1));
        var blob = TicketTestData.IssueServerTicket(services);

        // Длина ключа билета в рамке испорчена: рамка не разбирается до расшифровки.
        blob[0] = 0xFF;

        var ticket = ServerTicket.Decrypt(
            blob, TicketTestData.SecureKey(services), services.Settings, services.Streams, services.Kerberos, out var failure);

        Assert.Null(ticket);
        Assert.Equal(ServerTicket.MalformedFailure, failure);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Encrypt_WrongSessionKeySize_Throws(int version)
    {
        var services = TestSupport.CreateServices(TicketTestData.Settings(version));

        Assert.Throws<ArgumentException>(() => new ServerTicket
        {
            Timestamp = default,
            Source = TicketTestData.UserPid,
            SessionKey = TicketTestData.SessionKey[..^1],
        }.Encrypt(
            TicketTestData.SecureKey(services), services.Settings, services.Streams, services.Kerberos,
            new SequentialRandom()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Decrypt_WrongSessionKeySize_ReturnsSessionKeyFailure(int version)
    {
        var services = TestSupport.CreateServices(TicketTestData.Settings(version));

        var blob = Forge(services, version, writer =>
        {
            writer.WriteDateTime(NexDateTime.FromUniversalTime(TicketTestData.IssuedAt));
            writer.WritePid(TicketTestData.UserPid);
            writer.Write(TicketTestData.SessionKey.AsSpan(1));
        });

        var ticket = ServerTicket.Decrypt(
            blob, TicketTestData.SecureKey(services), services.Settings, services.Streams, services.Kerberos, out var failure);

        Assert.Null(ticket);
        Assert.Equal(ServerTicket.SessionKeyFailure, failure);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Decrypt_TruncatedPlain_ReturnsMalformed(int version)
    {
        var services = TestSupport.CreateServices(TicketTestData.Settings(version));

        var blob = Forge(services, version, writer => writer.WriteU16(0x1234));

        var ticket = ServerTicket.Decrypt(
            blob, TicketTestData.SecureKey(services), services.Settings, services.Streams, services.Kerberos, out var failure);

        Assert.Null(ticket);
        Assert.Equal(ServerTicket.MalformedFailure, failure);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Decrypt_EmptyBlob_ReturnsNull(int version)
    {
        var services = TestSupport.CreateServices(TicketTestData.Settings(version));

        var ticket = ServerTicket.Decrypt(
            ReadOnlyMemory<byte>.Empty, TicketTestData.SecureKey(services), services.Settings, services.Streams,
            services.Kerberos, out var failure);

        Assert.Null(ticket);
        Assert.Equal(version == 0 ? ServerTicket.ChecksumFailure : ServerTicket.MalformedFailure, failure);
    }

    [Fact]
    public void Decrypt_FrameWithTrailer_ReturnsMalformed()
    {
        var services = TestSupport.CreateServices(TicketTestData.Settings(1));
        byte[] blob = [.. TicketTestData.IssueServerTicket(services), 0x00];

        var ticket = ServerTicket.Decrypt(
            blob, TicketTestData.SecureKey(services), services.Settings, services.Streams, services.Kerberos, out var failure);

        Assert.Null(ticket);
        Assert.Equal(ServerTicket.MalformedFailure, failure);
    }

    [Fact]
    public void Decrypt_BlobOfOtherVersion_IsRejected()
    {
        var version0 = TestSupport.CreateServices(TicketTestData.Settings(0));
        var version1 = TestSupport.CreateServices(TicketTestData.Settings(1));

        // Билет версии 1, разобранный как версия 0, не проходит контрольную сумму: рамка не развёрнута.
        var asPlain = ServerTicket.Decrypt(
            TicketTestData.IssueServerTicket(version1), TicketTestData.SecureKey(version0), version0.Settings,
            version0.Streams, version0.Kerberos, out var checksumFailure);

        // Билет версии 0, разобранный как версия 1, не проходит по рамке: первый блоб не вмещает второй.
        var asWrapped = ServerTicket.Decrypt(
            TicketTestData.IssueServerTicket(version0), TicketTestData.SecureKey(version1), version1.Settings,
            version1.Streams, version1.Kerberos, out var frameFailure);

        Assert.Null(asPlain);
        Assert.Null(asWrapped);
        Assert.Equal(ServerTicket.ChecksumFailure, checksumFailure);
        Assert.Equal(ServerTicket.MalformedFailure, frameFailure);
    }

    [Fact]
    public void NullArguments_Throw()
    {
        var services = TestSupport.CreateServices(TicketTestData.Settings(1));
        var blob = TicketTestData.IssueServerTicket(services);
        var ticket = new ServerTicket
        {
            Timestamp = default,
            Source = TicketTestData.UserPid,
            SessionKey = TicketTestData.SessionKey,
        };

        Assert.Throws<ArgumentNullException>(
            () => ticket.Encrypt(
                ReadOnlySpan<byte>.Empty, null!, services.Streams, services.Kerberos, new SequentialRandom()));
        Assert.Throws<ArgumentNullException>(
            () => ServerTicket.Decrypt(
                blob, ReadOnlySpan<byte>.Empty, null!, services.Streams, services.Kerberos, out _));
    }

    // Собирает блоб билета с произвольным открытым текстом: версия 0 шифрует его сразу,
    // версия 1 оборачивает рамкой с нулевым ключом билета.
    private static byte[] Forge(ProtocolServices services, int version, Action<IStreamWriter> write)
    {
        var writer = services.Streams.CreateWriter(services.Settings);
        write(writer);

        var secureKey = TicketTestData.SecureKey(services);
        if (version == 0)
        {
            return services.Kerberos.Encrypt(secureKey, writer.Bytes.Span);
        }

        var ticketKey = new byte[ServerTicket.TicketKeySize];
        var output = services.Streams.CreateWriter(services.Settings);
        output.WriteBuffer(ticketKey);
        output.WriteBuffer(services.Kerberos.Encrypt(services.Kerberos.DeriveTicketKey(secureKey, ticketKey), writer.Bytes.Span));
        return output.ToArray();
    }
}
