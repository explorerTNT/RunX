using System.Buffers.Binary;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Кадры WebSocket (RFC 6455): коды операций, заголовок кадров сервера и снятие маски.
/// </summary>
public static class WebSocketFrame
{
    /// <summary>Код операции продолжения фрагментированного сообщения.</summary>
    public const byte ContinuationOpcode = 0x0;

    /// <summary>Код операции текстового сообщения.</summary>
    public const byte TextOpcode = 0x1;

    /// <summary>Код операции двоичного сообщения.</summary>
    public const byte BinaryOpcode = 0x2;

    /// <summary>Код операции кадра закрытия.</summary>
    public const byte CloseOpcode = 0x8;

    /// <summary>Код операции PING.</summary>
    public const byte PingOpcode = 0x9;

    /// <summary>Код операции PONG.</summary>
    public const byte PongOpcode = 0xA;

    /// <summary>
    /// Наибольшая полезная нагрузка, которая кодируется семью битами длины.
    /// Она же является пределом полезной нагрузки контрольного кадра.
    /// </summary>
    public const int ShortPayloadLimit = 125;

    /// <summary>Код длины, за которым следует 16-битная длина.</summary>
    public const byte MediumLengthCode = 126;

    /// <summary>Код длины, за которым следует 64-битная длина.</summary>
    public const byte LongLengthCode = 127;

    /// <summary>Наибольший заголовок кадра: два байта и восемь байт длины.</summary>
    public const int MaxHeaderSize = 10;

    /// <summary>Полезная нагрузка кадра закрытия с кодом 1000 (нормальное закрытие).</summary>
    public static ReadOnlySpan<byte> CloseNormalPayload => [0x03, 0xE8];

    /// <summary>Полезная нагрузка кадра закрытия с кодом 1002 (ошибка протокола).</summary>
    public static ReadOnlySpan<byte> ProtocolErrorClosePayload => [0x03, 0xEA];

    /// <summary>Проверяет, является ли код операции кодом контрольного кадра.</summary>
    public static bool IsControl(byte opcode) => opcode >= CloseOpcode;

    /// <summary>
    /// Записывает заголовок кадра сервера: FIN установлен, маски нет.
    /// Возвращает размер заголовка.
    /// </summary>
    public static int WriteHeader(Span<byte> destination, byte opcode, int payloadLength)
    {
        destination[0] = (byte)(0x80 | opcode);

        if (payloadLength <= ShortPayloadLimit)
        {
            destination[1] = (byte)payloadLength;
            return 2;
        }

        if (payloadLength <= ushort.MaxValue)
        {
            destination[1] = MediumLengthCode;
            BinaryPrimitives.WriteUInt16BigEndian(destination[2..], (ushort)payloadLength);
            return 4;
        }

        destination[1] = LongLengthCode;
        BinaryPrimitives.WriteUInt64BigEndian(destination[2..], (ulong)payloadLength);
        return MaxHeaderSize;
    }

    /// <summary>
    /// Снимает маску с части полезной нагрузки, начиная с заданного смещения внутри ключа маски.
    /// </summary>
    public static void ApplyMask(Span<byte> payload, ReadOnlySpan<byte> mask, int offset)
    {
        for (var index = 0; index < payload.Length; index++)
        {
            payload[index] ^= mask[(offset + index) & 3];
        }
    }
}
