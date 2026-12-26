using System.Buffers.Binary;

namespace RunX.Admin.Domain;

/// <summary>
/// Соответствие внутреннего идентификатора аккаунта RunX (случайное 64-битовое число) идентификатору
/// панели (GUID). Значение занимает старшие 64 бита GUID, младшие остаются нулями, поэтому
/// соответствие взаимно однозначное и обратимое, а шестнадцатеричная форма идентификатора RunX
/// остаётся началом записи GUID без дефисов. Кроме самого идентификатора, GUID ничего не несёт.
/// </summary>
public static class RunXAccountId
{
    /// <summary>Число шестнадцатеричных цифр в идентификаторе RunX.</summary>
    public const int HexLength = 16;

    /// <summary>GUID панели для значения идентификатора RunX.</summary>
    public static Guid ToGuid(ulong value) =>
        new(
            unchecked((int)(uint)(value >> 32)),
            unchecked((short)(ushort)((value >> 16) & 0xFFFF)),
            unchecked((short)(ushort)(value & 0xFFFF)),
            new byte[8]);

    /// <summary>Значение идентификатора RunX или null, если GUID построен не этим соответствием.</summary>
    public static ulong? ToValue(Guid id)
    {
        // Младшие восемь байт обязаны быть нулями, иначе GUID построен иначе.
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes);
        if (bytes[8..].IndexOfAnyExcept((byte)0) >= 0)
        {
            return null;
        }

        // В байтах GUID первые три компонента лежат с обратным порядком байт, как в ToByteArray.
        var high = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        var middle = BinaryPrimitives.ReadUInt16LittleEndian(bytes[4..]);
        var low = BinaryPrimitives.ReadUInt16LittleEndian(bytes[6..]);
        return ((ulong)high << 32) | ((ulong)middle << 16) | low;
    }

    /// <summary>Шестнадцатеричная форма идентификатора RunX (16 цифр) или GUID, если соответствия нет.</summary>
    public static string Format(Guid id) =>
        ToValue(id) is { } value ? value.ToString("x16") : id.ToString("D");
}
