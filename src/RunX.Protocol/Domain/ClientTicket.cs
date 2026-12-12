using System.Diagnostics.CodeAnalysis;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Билет клиента: то, что клиент получает на точке выдачи и хранит у себя. Открытый текст:
/// ключ сессии (KerberosKeySize байт), PID защищённой точки и внутренний блоб, то есть
/// <see cref="ServerTicket"/>. Шифруется ключом клиента, который точка выдачи возвращает
/// клиенту отдельно.
/// </summary>
public sealed class ClientTicket
{
    /// <summary>Ключ сессии. Длина равна <see cref="NexSettings.KerberosKeySize"/> настроек.</summary>
    public required byte[] SessionKey { get; init; }

    /// <summary>PID защищённой точки, которой предназначен билет.</summary>
    public ulong Target { get; init; }

    /// <summary>Билет сервера в зашифрованном виде.</summary>
    public required byte[] Internal { get; init; }

    /// <summary>Шифрует билет ключом клиента: RC4 с контрольной суммой HMAC-MD5.</summary>
    /// <exception cref="ArgumentException">
    /// Ключ сессии отличается по длине от <see cref="NexSettings.KerberosKeySize"/>.
    /// </exception>
    public byte[] Encrypt(
        ReadOnlySpan<byte> key,
        NexSettings settings,
        IStreamFactory streams,
        IKerberosCrypto kerberos)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(streams);
        ArgumentNullException.ThrowIfNull(kerberos);

        if (SessionKey.Length != settings.KerberosKeySize)
        {
            throw new ArgumentException(
                $"Ключ сессии занимает {SessionKey.Length} байт, а размер ключа Kerberos в настройках {settings.KerberosKeySize}.",
                nameof(SessionKey));
        }

        var writer = streams.CreateWriter(settings);
        writer.Write(SessionKey);
        writer.WritePid(Target);
        writer.WriteBuffer(Internal);
        return kerberos.Encrypt(key, writer.Bytes.Span);
    }

    /// <summary>
    /// Расшифровывает билет ключом клиента. false, если контрольная сумма не совпала
    /// или открытый текст оборван, содержит хвост либо ключ сессии иной длины.
    /// </summary>
    public static bool TryDecrypt(
        ReadOnlyMemory<byte> data,
        ReadOnlySpan<byte> key,
        NexSettings settings,
        IStreamFactory streams,
        IKerberosCrypto kerberos,
        [NotNullWhen(true)] out ClientTicket? ticket)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(streams);
        ArgumentNullException.ThrowIfNull(kerberos);

        ticket = null;
        if (!kerberos.TryDecrypt(key, data, out var plain))
        {
            return false;
        }

        var reader = streams.CreateReader(plain, settings);
        var sessionKey = reader.ReadBytes(settings.KerberosKeySize).ToArray();
        var target = reader.ReadPid();
        var internalData = reader.ReadBuffer().ToArray();
        if (reader.HasError || reader.Remaining != 0)
        {
            return false;
        }

        ticket = new ClientTicket { SessionKey = sessionKey, Target = target, Internal = internalData };
        return true;
    }
}
