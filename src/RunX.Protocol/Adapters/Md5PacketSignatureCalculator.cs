using System.Security.Cryptography;
using System.Text;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Вычислитель подписи пакета PRUDP-Lite на MD5 и HMAC-MD5. Подписывается только CONNECT
/// с флагом <see cref="PrudpFlags.NeedAck"/>: подпись доказывает, что отправитель знает ключ доступа.
/// Остальные пакеты не подписываются.
/// </summary>
/// <remarks>
/// Подпись = HMAC-MD5(md5(ключ доступа), md5(ключ доступа) || подпись соединения).
/// Функция чистая: результат зависит только от аргументов.
/// MD5 и HMAC-MD5 криптографически нестойки и применяются исключительно для совместимости
/// с протоколом, а не для защиты данных: клиент вычисляет подпись тем же способом,
/// и заменить алгоритм нельзя. Предупреждение анализатора о слабом алгоритме отключено
/// намеренно и только для метода <see cref="Compute"/>.
/// </remarks>
public sealed class Md5PacketSignatureCalculator : IPacketSignatureCalculator
{
    /// <inheritdoc />
    public byte[]? Compute(string accessKey, PrudpPacket packet, ReadOnlyMemory<byte> connectionSignature)
    {
        ArgumentNullException.ThrowIfNull(accessKey);
        ArgumentNullException.ThrowIfNull(packet);

        if (packet.Type != PrudpPacketType.Connect || !packet.HasFlag(PrudpFlags.NeedAck))
        {
            return null;
        }

#pragma warning disable CA5351 // MD5 и HMAC-MD5 нужны только для совместимости с протоколом, см. remarks.
        var key = MD5.HashData(Encoding.UTF8.GetBytes(accessKey));

        var data = new byte[key.Length + connectionSignature.Length];
        key.CopyTo(data, 0);
        connectionSignature.Span.CopyTo(data.AsSpan(key.Length));

        return HMACMD5.HashData(key, data);
#pragma warning restore CA5351
    }
}
