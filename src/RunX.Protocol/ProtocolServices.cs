using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.Protocol;

/// <summary>
/// Набор сервисов протокола за интерфейсами портов: то, с чем работает код, использующий библиотеку.
/// Конструктор открыт, чтобы можно было собрать собственный набор с заменёнными адаптерами.
/// </summary>
public sealed class ProtocolServices
{
    /// <summary>
    /// Создаёт набор сервисов. Все сервисы обязательны и задаются интерфейсами портов.
    /// </summary>
    public ProtocolServices(
        NexSettings settings,
        IStreamFactory streams,
        IPacketEncoder packetEncoder,
        IPacketDecoder packetDecoder,
        IRmcEncoder rmcEncoder,
        IRmcDecoder rmcDecoder,
        IConnectionSignatureProvider connectionSignatures,
        IPacketSignatureCalculator packetSignatures,
        ISecureRandom secureRandom,
        IKerberosCrypto kerberos)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(streams);
        ArgumentNullException.ThrowIfNull(packetEncoder);
        ArgumentNullException.ThrowIfNull(packetDecoder);
        ArgumentNullException.ThrowIfNull(rmcEncoder);
        ArgumentNullException.ThrowIfNull(rmcDecoder);
        ArgumentNullException.ThrowIfNull(connectionSignatures);
        ArgumentNullException.ThrowIfNull(packetSignatures);
        ArgumentNullException.ThrowIfNull(secureRandom);
        ArgumentNullException.ThrowIfNull(kerberos);

        Settings = settings;
        Streams = streams;
        PacketEncoder = packetEncoder;
        PacketDecoder = packetDecoder;
        RmcEncoder = rmcEncoder;
        RmcDecoder = rmcDecoder;
        ConnectionSignatures = connectionSignatures;
        PacketSignatures = packetSignatures;
        SecureRandom = secureRandom;
        Kerberos = kerberos;
    }

    /// <summary>Настройки, с которыми работают сервисы набора.</summary>
    public NexSettings Settings { get; }

    /// <summary>Фабрика потоков чтения и записи.</summary>
    public IStreamFactory Streams { get; }

    /// <summary>Кодировщик пакетов.</summary>
    public IPacketEncoder PacketEncoder { get; }

    /// <summary>Декодер пакетов.</summary>
    public IPacketDecoder PacketDecoder { get; }

    /// <summary>Кодировщик сообщений RMC.</summary>
    public IRmcEncoder RmcEncoder { get; }

    /// <summary>Декодер сообщений RMC.</summary>
    public IRmcDecoder RmcDecoder { get; }

    /// <summary>Поставщик подписи соединения.</summary>
    public IConnectionSignatureProvider ConnectionSignatures { get; }

    /// <summary>Вычислитель подписи пакета.</summary>
    public IPacketSignatureCalculator PacketSignatures { get; }

    /// <summary>Источник случайных байт для ключей сессий и билетов.</summary>
    public ISecureRandom SecureRandom { get; }

    /// <summary>Криптография билетов.</summary>
    public IKerberosCrypto Kerberos { get; }
}
