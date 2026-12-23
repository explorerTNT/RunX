using System.Text;

namespace RunX.Npln.Domain;

/// <summary>
/// Маркер возобновления подписки на присутствие. Он описывает весь перечисленный набор, а не только изменение:
/// маркер из одних изменений расходится с набором, который держит клиент, и измеренно опустошает список друзей
/// с ошибкой связи. Кодирование: base64 от protobuf-записи repeated Entry, где Entry { string id = 1; bytes token = 2; }
/// с пустым token, по одной записи на каждого перечисленного игрока.
/// </summary>
public static class NplnPresenceResumeToken
{
    private const int EntryFieldNumber = 1;
    private const int IdFieldNumber = 1;
    private const int TokenFieldNumber = 2;

    /// <summary>Маркер для набора имён игроков в том порядке, в котором они перечислены.</summary>
    public static string Encode(IEnumerable<string> userNames)
    {
        var raw = new MemoryStream();
        foreach (var userName in userNames)
        {
            var id = Encoding.UTF8.GetBytes(userName);
            var entry = new MemoryStream();
            WriteBytesHeader(entry, IdFieldNumber, id.Length);
            entry.Write(id, 0, id.Length);
            WriteBytesHeader(entry, TokenFieldNumber, 0);
            var entryBytes = entry.ToArray();
            WriteBytesHeader(raw, EntryFieldNumber, entryBytes.Length);
            raw.Write(entryBytes, 0, entryBytes.Length);
        }

        return Convert.ToBase64String(raw.ToArray());
    }

    /// <summary>Заголовок поля bytes: номер поля, тип 2 и длина varint.</summary>
    private static void WriteBytesHeader(Stream stream, int fieldNumber, int length)
    {
        stream.WriteByte((byte)((fieldNumber << 3) | 2));
        WriteVarint(stream, (uint)length);
    }

    private static void WriteVarint(Stream stream, uint value)
    {
        while (value >= 0x80)
        {
            stream.WriteByte((byte)(value | 0x80));
            value >>= 7;
        }

        stream.WriteByte((byte)value);
    }
}
