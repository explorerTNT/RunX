using System.Buffers.Binary;

namespace RunX.Protocol.Domain;

/// <summary>
/// Сводное подтверждение (флаг MULTI-ACK у пакета DATA). Полезная нагрузка:
/// [подпоток u8][число дополнительных номеров u8][базовый номер u16][дополнительные номера u16].
/// Базовый номер подтверждает всё вплоть до него, дополнительные подтверждаются по отдельности.
/// </summary>
/// <param name="BaseSequence">Базовый номер подтверждения.</param>
/// <param name="ExtraSequences">Дополнительные номера подтверждения.</param>
public readonly record struct MultiAck(ushort BaseSequence, ushort[] ExtraSequences)
{
    /// <summary>Размер заголовка без дополнительных номеров.</summary>
    public const int HeaderSize = 4;

    /// <summary>
    /// Разбирает полезную нагрузку пакета MULTI-ACK. null, если данных меньше заголовка.
    /// Дополнительные номера читаются столько, сколько помещается в полезной нагрузке.
    /// </summary>
    public static MultiAck? Parse(ReadOnlyMemory<byte> payload)
    {
        if (payload.Length < HeaderSize)
        {
            return null;
        }

        var span = payload.Span;
        var count = (payload.Length - HeaderSize) / sizeof(ushort);
        var extras = new ushort[Math.Min(span[1], count)];

        for (var index = 0; index < extras.Length; index++)
        {
            extras[index] = BinaryPrimitives.ReadUInt16LittleEndian(span[(HeaderSize + index * sizeof(ushort))..]);
        }

        return new MultiAck(BinaryPrimitives.ReadUInt16LittleEndian(span[2..]), extras);
    }
}
