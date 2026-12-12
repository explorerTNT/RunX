using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestDoubles;

/// <summary>
/// Разобранный ответ точки выдачи билетов. Поля, которых в раскладке нет, остаются пустыми.
/// </summary>
internal sealed class LoginReply
{
    /// <summary>Код результата (только Login и LoginEx).</summary>
    public uint Result { get; private set; }

    /// <summary>PID пользователя.</summary>
    public ulong Pid { get; private set; }

    /// <summary>Билет клиента в зашифрованном виде.</summary>
    public byte[] Ticket { get; private set; } = [];

    /// <summary>Адрес защищённой точки.</summary>
    public StationUrl Station { get; private set; } = new();

    /// <summary>Специальные протоколы (только Login и LoginEx).</summary>
    public List<byte> SpecialProtocols { get; private set; } = [];

    /// <summary>Специальная станция (только Login и LoginEx).</summary>
    public StationUrl SpecialStation { get; private set; } = new();

    /// <summary>Серверное время.</summary>
    public NexDateTime ServerTime { get; private set; }

    /// <summary>Имя сервера.</summary>
    public string ServerName { get; private set; } = string.Empty;

    /// <summary>Ключ источника шестнадцатеричной строкой.</summary>
    public string SourceKey { get; private set; } = string.Empty;

    /// <summary>Версия структуры из заголовка (только LoginWithContext).</summary>
    public byte StructureVersion { get; private set; }

    /// <summary>Читает плоский ответ Login и LoginEx.</summary>
    public static LoginReply ReadLogin(IStreamReader reader)
    {
        var reply = new LoginReply
        {
            Result = reader.ReadU32(),
            Pid = reader.ReadPid(),
            Ticket = reader.ReadBuffer().ToArray(),
        };

        // Данные подключения идут структурой: при заголовках структур уровень обрамлён рамкой
        // из байта версии и блоба с полем длины.
        if (reader.Settings.StructHeader)
        {
            _ = reader.ReadU8();
        }

        reply.ReadConnectionData(reader.Settings.StructHeader ? reader.ReadSubstream() : reader);

        reply.ServerName = reader.ReadString();
        if (reader.Settings.NexVersion >= 40000)
        {
            reply.SourceKey = reader.ReadString();
        }

        Assert.False(reader.HasError);
        Assert.Equal(0, reader.Remaining);
        return reply;
    }

    /// <summary>Читает ответ LoginWithContext: структуру в рамке.</summary>
    public static LoginReply ReadWithContext(IStreamReader reader)
    {
        var version = reader.ReadU8();
        var content = reader.ReadSubstream();
        var reply = new LoginReply
        {
            StructureVersion = version,
            Pid = content.ReadPid(),
            Ticket = content.ReadBuffer().ToArray(),
            Station = content.ReadStationUrl(),
            ServerTime = new NexDateTime(content.ReadDateTime()),
            ServerName = content.ReadString(),
            SourceKey = content.ReadString(),
        };

        Assert.False(content.HasError);
        Assert.Equal(0, content.Remaining);
        TestSupport.AssertConsumed(reader);
        return reply;
    }

    private void ReadConnectionData(IStreamReader reader)
    {
        Station = reader.ReadStationUrl();
        SpecialProtocols = reader.ReadList(item => item.ReadU8());
        SpecialStation = reader.ReadStationUrl();
        ServerTime = new NexDateTime(reader.ReadDateTime());
    }
}
