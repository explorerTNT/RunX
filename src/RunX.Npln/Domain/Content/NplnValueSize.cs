namespace RunX.Npln.Domain.Content;

/// <summary>
/// Размер полей документа в кодировке протокола. Нужен домену, чтобы ограничить документ до записи:
/// в хранилище нет кодировщика, поэтому размеры полей считаются по правилам protobuf (варинт, длина,
/// сообщение), как их записал бы кодировщик nn.npln.common.Value.
/// </summary>
public static class NplnValueSize
{
    private const int EntryKey = 1;
    private const int EntryValue = 2;

    /// <summary>Размер словаря полей в байтах.</summary>
    public static long Of(NplnValue.Map fields)
    {
        long total = 0;
        foreach (var (key, value) in fields.Fields)
        {
            var body = Text(EntryKey, key) + Message(EntryValue, Of(value));
            total += Message(EntryKey, body);
        }

        return total;
    }

    /// <summary>Размер одного значения в байтах.</summary>
    public static long Of(NplnValue value) => value switch
    {
        NplnValue.Null => Tag(1) + 1,
        NplnValue.Flag => Tag(2) + 1,
        NplnValue.Integer integer => Tag(3) + Varint(integer.Content),
        NplnValue.Float => Tag(4) + 4,
        NplnValue.Double => Tag(5) + 8,
        NplnValue.Moment moment => Tag(6) + Varint(Moment(moment.Content)) + Moment(moment.Content),
        NplnValue.Text text => Text(7, text.Content),
        NplnValue.Bytes bytes => Tag(8) + Varint(bytes.Content.Length) + bytes.Content.Length,
        NplnValue.Array array => Tag(9) + Varint(Array(array)) + Array(array),
        NplnValue.Map map => Tag(10) + Varint(Of(map)) + Of(map),
        NplnValue.Reference reference => Text(11, reference.Content),
        _ => 0,
    };

    private static long Array(NplnValue.Array array)
    {
        long total = 0;
        foreach (var item in array.Items)
        {
            total += Message(1, Of(item));
        }

        return total;
    }

    private static long Moment(DateTimeOffset moment)
    {
        var seconds = moment.ToUnixTimeSeconds();
        var nanos = (moment.UtcTicks - DateTimeOffset.UnixEpoch.UtcTicks) % TimeSpan.TicksPerSecond * 100;
        var size = 0L;
        if (seconds != 0)
        {
            size += Tag(1) + Varint(seconds);
        }

        return nanos != 0 ? size + Tag(2) + Varint(nanos) : size;
    }

    private static long Message(int field, long body) => Tag(field) + Varint(body) + body;

    private static long Text(int field, string text)
    {
        var bytes = System.Text.Encoding.UTF8.GetByteCount(text);
        return Tag(field) + Varint(bytes) + bytes;
    }

    private static long Tag(int field) => Varint((long)field << 3);

    private static long Varint(long value)
    {
        if (value < 0)
        {
            return 10;
        }

        var size = 1;
        while (value >= 0x80)
        {
            value >>= 7;
            size++;
        }

        return size;
    }
}
