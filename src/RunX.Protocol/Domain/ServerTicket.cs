using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Билет сервера (защищённой точки): внутренний блоб клиентского билета. Открытый текст:
/// метка времени выпуска, PID пользователя и ключ сессии. Прочитать его может только
/// защищённая точка: блоб зашифрован её ключом.
/// </summary>
/// <remarks>
/// Версия 0 шифрует блоб ключом защищённой точки. Версия <see cref="RandomTicketKeyVersion"/>
/// добавляет случайный ключ билета: блоб шифруется производным ключом, а в линию идут
/// [ключ билета][зашифрованный блоб]. Случайный ключ берётся у <see cref="ISecureRandom"/>.
/// </remarks>
public sealed class ServerTicket
{
    /// <summary>Длина случайного ключа билета в версии 1 в байтах.</summary>
    public const int TicketKeySize = 16;

    /// <summary>Номер версии билета со случайным ключом билета.</summary>
    public const int RandomTicketKeyVersion = 1;

    /// <summary>Причина отказа: контрольная сумма не совпала, то есть ключ чужой или билет испорчен.</summary>
    public const string ChecksumFailure = "контрольная сумма билета не совпала";

    /// <summary>Причина отказа: рамка или открытый текст билета не разобрались.</summary>
    public const string MalformedFailure = "билет не разобран";

    /// <summary>Причина отказа: ключ сессии в билете иной длины, чем требует профиль.</summary>
    public const string SessionKeyFailure = "размер ключа сессии в билете неверен";

    /// <summary>Метка времени выпуска.</summary>
    public required NexDateTime Timestamp { get; init; }

    /// <summary>PID пользователя, которому выдан билет.</summary>
    public ulong Source { get; init; }

    /// <summary>Ключ сессии. Длина равна <see cref="NexSettings.KerberosKeySize"/> настроек.</summary>
    public required byte[] SessionKey { get; init; }

    /// <summary>
    /// Шифрует билет ключом защищённой точки, а в версии 1 ещё и случайным ключом билета.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Ключ сессии отличается по длине от <see cref="NexSettings.KerberosKeySize"/>.
    /// </exception>
    public byte[] Encrypt(
        ReadOnlySpan<byte> secureKey,
        NexSettings settings,
        IStreamFactory streams,
        IKerberosCrypto kerberos,
        ISecureRandom random)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(streams);
        ArgumentNullException.ThrowIfNull(kerberos);
        ArgumentNullException.ThrowIfNull(random);

        if (SessionKey.Length != settings.KerberosKeySize)
        {
            throw new ArgumentException(
                $"Ключ сессии занимает {SessionKey.Length} байт, а размер ключа Kerberos в настройках {settings.KerberosKeySize}.",
                nameof(SessionKey));
        }

        var writer = streams.CreateWriter(settings);
        writer.WriteDateTime(Timestamp);
        writer.WritePid(Source);
        writer.Write(SessionKey);

        if (settings.KerberosTicketVersion != RandomTicketKeyVersion)
        {
            return kerberos.Encrypt(secureKey, writer.Bytes.Span);
        }

        var ticketKey = random.GetBytes(TicketKeySize);
        var encrypted = kerberos.Encrypt(kerberos.DeriveTicketKey(secureKey, ticketKey), writer.Bytes.Span);

        var output = streams.CreateWriter(settings);
        output.WriteBuffer(ticketKey);
        output.WriteBuffer(encrypted);
        return output.ToArray();
    }

    /// <summary>
    /// Расшифровывает билет ключом защищённой точки. null, при этом <paramref name="failure"/>
    /// называет причину отказа без данных билета.
    /// </summary>
    public static ServerTicket? Decrypt(
        ReadOnlyMemory<byte> data,
        ReadOnlySpan<byte> secureKey,
        NexSettings settings,
        IStreamFactory streams,
        IKerberosCrypto kerberos,
        out string? failure)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(streams);
        ArgumentNullException.ThrowIfNull(kerberos);

        var key = secureKey;
        var sealedData = data;

        // Версия 1: сначала разворачивается рамка из случайного ключа билета и зашифрованного блоба.
        if (settings.KerberosTicketVersion == RandomTicketKeyVersion)
        {
            var frame = streams.CreateReader(data, settings);
            var ticketKey = frame.ReadBuffer();
            var inner = frame.ReadBuffer();
            if (frame.HasError || frame.Remaining != 0)
            {
                failure = MalformedFailure;
                return null;
            }

            key = kerberos.DeriveTicketKey(secureKey, ticketKey.Span);
            sealedData = inner;
        }

        if (!kerberos.TryDecrypt(key, sealedData, out var plain))
        {
            failure = ChecksumFailure;
            return null;
        }

        var reader = streams.CreateReader(plain, settings);
        var ticket = new ServerTicket
        {
            Timestamp = new NexDateTime(reader.ReadDateTime()),
            Source = reader.ReadPid(),
            SessionKey = reader.ReadAll().ToArray(),
        };

        if (reader.HasError)
        {
            failure = MalformedFailure;
            return null;
        }

        // Ключ сессии занимает весь остаток: другой размер означает билет не по профилю.
        if (ticket.SessionKey.Length != settings.KerberosKeySize)
        {
            failure = SessionKeyFailure;
            return null;
        }

        failure = null;
        return ticket;
    }
}
