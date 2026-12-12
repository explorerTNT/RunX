using System.Security.Cryptography;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Рукопожатие PRUDP соединения: SYN и CONNECT. Запоминает подпись соединения, согласует
/// версию и хранит ответ CONNECT, чтобы повтор пакета получил тот же ответ.
/// </summary>
/// <remarks>Не потокобезопасен: используется только потоком приёма соединения.</remarks>
public sealed class PrudpHandshake
{
    private byte[]? _connectionSignature;
    private byte[]? _connectResponse;
    private byte _minorVersion;
    private uint _supportedFunctions;

    /// <summary>Адресация пакетов. Задаётся на SYN: сервер отвечает как порт, к которому обратился клиент.</summary>
    public PrudpRoute Route { get; private set; }

    /// <summary>
    /// Запоминает адресацию и согласует версию: младшая версия берётся наименьшая из версий
    /// сервера и клиента, набор функций является их пересечением.
    /// </summary>
    public void AcceptSyn(PrudpPacket syn, NexSettings settings)
    {
        Route = new PrudpRoute(syn.DestType, syn.DestPort, syn.SourceType, syn.SourcePort);
        _minorVersion = (byte)Math.Min(Math.Clamp(settings.PrudpMinorVersion, 0, byte.MaxValue), syn.MinorVersion);
        _supportedFunctions = (uint)settings.SupportedFunctions & syn.SupportedFunc;
    }

    /// <summary>
    /// Возвращает подпись соединения, создавая её при первом обращении. Подпись создаётся один
    /// раз на соединение: повторный SYN получает тот же ответ, иначе подпись клиента в CONNECT
    /// не совпала бы с подписью сервера.
    /// </summary>
    public byte[] GetOrCreateSignature(IConnectionSignatureProvider provider) =>
        _connectionSignature ??= provider.CreateSignature();

    /// <summary>Создаёт SYN+ACK с подписью соединения и согласованной версией.</summary>
    public PrudpPacket CreateSynAck(ReadOnlyMemory<byte> signature)
    {
        var packet = Route.Create(PrudpPacketType.Syn, PrudpFlags.Ack | PrudpFlags.HasSize);
        packet.ConnectionSignature = signature.ToArray();
        packet.MinorVersion = _minorVersion;
        packet.SupportedFunc = _supportedFunctions;
        return packet;
    }

    /// <summary>
    /// Проверяет подпись клиента в CONNECT: она строится на подписи соединения и доказывает
    /// знание ключа доступа. Пакет без подписи или без флага NeedAck подтверждения не даёт.
    /// </summary>
    public bool VerifyConnect(PrudpPacket connect, string accessKey, IPacketSignatureCalculator calculator)
    {
        // Без SYN сервер не выдавал подпись соединения: проверять подпись клиента нечем.
        if (_connectionSignature is null || connect.Signature is not { Length: > 0 })
        {
            return false;
        }

        var expected = calculator.Compute(accessKey, connect, _connectionSignature);
        return expected is not null && CryptographicOperations.FixedTimeEquals(expected, connect.Signature);
    }

    /// <summary>Создаёт CONNECT+ACK и запоминает его полезную нагрузку для ответа на повтор CONNECT.</summary>
    public PrudpPacket CreateConnectAck(ReadOnlyMemory<byte> response)
    {
        _connectResponse = response.ToArray();
        return CreateConnectAck();
    }

    /// <summary>Создаёт CONNECT+ACK с запомненной полезной нагрузкой.</summary>
    public PrudpPacket CreateConnectAck()
    {
        var packet = Route.Create(PrudpPacketType.Connect, PrudpFlags.Ack | PrudpFlags.HasSize, packetId: 1);
        packet.MinorVersion = _minorVersion;
        packet.SupportedFunc = _supportedFunctions;
        packet.Payload = _connectResponse ?? [];
        return packet;
    }
}
