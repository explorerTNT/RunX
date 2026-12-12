using System.Text;
using RunX.Protocol;
using RunX.Protocol.Domain;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Собственные данные для проверок билетов: синтетические учётные записи, ключи и настройки.
/// Все значения придуманы для тестов, данных реальных игр здесь нет.
/// </summary>
internal static class TicketTestData
{
    /// <summary>PID защищённой точки.</summary>
    public const ulong SecurePid = 1;

    /// <summary>PID пользователя.</summary>
    public const ulong UserPid = 1000000007;

    /// <summary>Пароль защищённой точки, придуманный для тестов.</summary>
    public const string SecurePassword = "runx-test-secure-password";

    /// <summary>Другой пароль защищённой точки: имитирует чужой ключ.</summary>
    public const string OtherSecurePassword = "another-test-secure-password";

    /// <summary>Момент выпуска билета: совпадает со стартом управляемых часов.</summary>
    public static readonly DateTimeOffset IssuedAt = ManualClock.StartUtcNow;

    /// <summary>Ключ шифрования билета клиента: 16 синтетических байт.</summary>
    public static byte[] SourceKey { get; } = Convert.FromHexString("00112233445566778899aabbccddeeff");

    /// <summary>Ключ сессии длиной KerberosKeySize профиля Switch: 32 синтетических байта.</summary>
    public static byte[] SessionKey { get; } = Convert.FromHexString(
        "000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f");

    /// <summary>Учётная запись защищённой точки.</summary>
    public static SecureAccount Account { get; } = new(SecurePid, SecurePassword);

    /// <summary>
    /// Профиль с заданной версией билета: заголовки структур, PID 8 байт, ключ 32 байта,
    /// новая деривация. Остальные поля профиля на билеты не влияют.
    /// </summary>
    public static NexSettings Settings(int ticketVersion) => new()
    {
        NexVersion = 40000,
        StructHeader = true,
        PidSize = 8,
        KerberosKeySize = 32,
        KerberosKeyDerivation = KeyDerivationKind.New,
        KerberosTicketVersion = ticketVersion,
    };

    /// <summary>Настройки защищённой точки. Без аргумента срок действия билета одна минута.</summary>
    public static SecureEndpointOptions SecureOptions(TimeSpan? lifetime = null) => new()
    {
        Account = Account,
        TicketLifetime = lifetime ?? TimeSpan.FromMinutes(1),
    };

    /// <summary>Возвращает ключ защищённой точки по настройкам профиля.</summary>
    public static byte[] SecureKey(ProtocolServices? services = null, string password = SecurePassword) =>
        (services ?? TestSupport.Services).Kerberos.DeriveKey(
            Encoding.UTF8.GetBytes(password), SecurePid, TestSupport.SwitchSettings.KerberosKeyDerivation);

    /// <summary>
    /// Собирает полезную нагрузку CONNECT из билета сервера и запроса: PID, номер соединения
    /// клиента и контрольное число, зашифрованные ключом сессии.
    /// </summary>
    public static byte[] ConnectPayload(ProtocolServices services, byte[] serverTicket, byte[] sessionKey, uint check)
    {
        var request = services.Streams.CreateWriter(services.Settings);
        request.WritePid(UserPid);
        request.WriteU32(0x1234);
        request.WriteU32(check);

        var payload = services.Streams.CreateWriter(services.Settings);
        payload.WriteBuffer(serverTicket);
        payload.WriteBuffer(services.Kerberos.Encrypt(sessionKey, request.Bytes.Span));
        return payload.ToArray();
    }

    /// <summary>Выпускает билет сервера для пользователя с заданным ключом сессии и меткой времени.</summary>
    public static byte[] IssueServerTicket(
        ProtocolServices services,
        byte[]? sessionKey = null,
        ulong source = UserPid,
        NexDateTime? timestamp = null,
        string password = SecurePassword)
    {
        return new ServerTicket
        {
            Timestamp = timestamp ?? NexDateTime.FromUniversalTime(IssuedAt),
            Source = source,
            SessionKey = sessionKey ?? SessionKey,
        }.Encrypt(SecureKey(services, password), services.Settings, services.Streams, services.Kerberos, new SequentialRandom());
    }

    /// <summary>
    /// Собирает действительную полезную нагрузку CONNECT: билет выпущен в момент старта
    /// управляемых часов, ключ сессии тестовый, контрольное число ноль.
    /// </summary>
    public static byte[] ValidPayload(ProtocolServices services) =>
        ConnectPayload(services, IssueServerTicket(services), SessionKey, 0);

    /// <summary>
    /// Собирает блоб билета сервера с произвольным ключом сессии, в том числе неверной длины:
    /// рамка версии 1 с нулевым ключом билета, внутри зашифрованный открытый текст.
    /// </summary>
    public static byte[] ForgeServerBlob(ProtocolServices services, byte[] sessionKey, NexDateTime? timestamp = null)
    {
        var writer = services.Streams.CreateWriter(services.Settings);
        writer.WriteDateTime(timestamp ?? NexDateTime.FromUniversalTime(IssuedAt));
        writer.WritePid(UserPid);
        writer.Write(sessionKey);

        var ticketKey = new byte[ServerTicket.TicketKeySize];
        var output = services.Streams.CreateWriter(services.Settings);
        output.WriteBuffer(ticketKey);
        output.WriteBuffer(
            services.Kerberos.Encrypt(services.Kerberos.DeriveTicketKey(SecureKey(services), ticketKey), writer.Bytes.Span));
        return output.ToArray();
    }
}
