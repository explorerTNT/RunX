namespace RunX.Protocol.Domain;

/// <summary>
/// Настройки NEX, зависящие от версии: параметры, которые управляют представлением данных в линии.
/// Экземпляр неизменяемый, одно значение общего профиля используется всеми подключениями.
/// </summary>
public sealed class NexSettings
{
    /// <summary>Версия NEX, например 40000 для 4.0.0.</summary>
    public int NexVersion { get; init; }

    /// <summary>Версия клиента. Обязательна для NEX 4.4.0 и новее.</summary>
    public int ClientVersion { get; init; }

    /// <summary>Снабжать каждый уровень структуры заголовком с версией и длиной.</summary>
    public bool StructHeader { get; init; }

    /// <summary>Размер PID в байтах: 4 или 8.</summary>
    public int PidSize { get; init; }

    /// <summary>
    /// Ключ доступа, известный клиенту. Нужен только для подписи CONNECT и не является
    /// учётными данными пользователя. В логи не записывать.
    /// </summary>
    public string AccessKey { get; init; } = string.Empty;

    /// <summary>Версия PRUDP: 0 означает v0, 1 означает v1, 2 означает «Lite».</summary>
    public int PrudpVersion { get; init; }

    /// <summary>Младшая версия PRUDP.</summary>
    public int PrudpMinorVersion { get; init; }

    /// <summary>Набор поддерживаемых функций PRUDP.</summary>
    public int SupportedFunctions { get; init; }

    /// <summary>Транспорт.</summary>
    public TransportKind Transport { get; init; }

    /// <summary>Сжатие.</summary>
    public CompressionKind Compression { get; init; }

    /// <summary>Шифрование полезной нагрузки.</summary>
    public EncryptionKind Encryption { get; init; }

    /// <summary>Таймаут повторной отправки в секундах.</summary>
    public double ResendTimeout { get; init; }

    /// <summary>Предел повторных отправок.</summary>
    public int ResendLimit { get; init; }

    /// <summary>Таймаут ping в секундах.</summary>
    public double PingTimeout { get; init; }

    /// <summary>Размер фрагмента.</summary>
    public int FragmentSize { get; init; }

    /// <summary>Максимальный идентификатор подпотока.</summary>
    public int MaxSubstreamId { get; init; }

    /// <summary>Размер ключа Kerberos.</summary>
    public int KerberosKeySize { get; init; }

    /// <summary>Способ деривации ключа Kerberos.</summary>
    public KeyDerivationKind KerberosKeyDerivation { get; init; }

    /// <summary>Версия билета Kerberos.</summary>
    public int KerberosTicketVersion { get; init; }

    /// <summary>
    /// Возвращает профиль Switch (NEX 4) для заданного ключа доступа и версии NEX
    /// (например, 40000 для 4.0.0).
    /// </summary>
    /// <remarks>
    /// Профиль в одной строке: PRUDP v2 («Lite») поверх WebSocket, без шифрования на уровне PRUDP
    /// (конфиденциальность обеспечивает туннель WSS/TLS), PID размером 8 байт, заголовки структур
    /// включены и «новая» деривация ключа Kerberos.
    /// </remarks>
    public static NexSettings CreateSwitchProfile(string accessKey, int nexVersion)
    {
        ArgumentNullException.ThrowIfNull(accessKey);

        return new NexSettings
        {
            NexVersion = nexVersion,
            StructHeader = true,
            PidSize = 8,

            AccessKey = accessKey,
            PrudpVersion = 2, // «Lite»
            PrudpMinorVersion = 5,
            Transport = TransportKind.WebSocket,
            Compression = CompressionKind.None,
            Encryption = EncryptionKind.None, // конфиденциальность обеспечивает WSS/TLS
            ResendTimeout = 5,
            ResendLimit = 0,
            PingTimeout = 5,
            FragmentSize = 1300,
            MaxSubstreamId = 0,

            KerberosKeySize = 32,
            KerberosKeyDerivation = KeyDerivationKind.New,
            KerberosTicketVersion = 1,
        };
    }
}
