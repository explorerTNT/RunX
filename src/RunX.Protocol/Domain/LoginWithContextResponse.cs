using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Ответ LoginWithContext: структура результата в рамке [u8 версия][u32 длина][тело]
/// с PID пользователя, билетом, адресом защищённой точки, серверным временем, именем сервера
/// и ключом источника.
/// </summary>
/// <remarks>
/// Рамка пишется всегда, независимо от настройки заголовков структур: клиент ждёт от этого
/// метода именно структуру, а плоская раскладка ответа Login для него является ошибкой аргумента.
/// </remarks>
public sealed class LoginWithContextResponse
{
    /// <summary>Версия структуры в заголовке ответа.</summary>
    public const byte StructureVersion = 1;

    /// <summary>PID пользователя.</summary>
    public required ulong Pid { get; init; }

    /// <summary>Билет клиента, зашифрованный ключом источника.</summary>
    public required byte[] Ticket { get; init; }

    /// <summary>Адрес защищённой точки (адрес узла службы).</summary>
    public required StationUrl ServiceNodeUrl { get; init; }

    /// <summary>Серверное время UTC.</summary>
    public required NexDateTime ServerTime { get; init; }

    /// <summary>Имя сервера (строка возврата).</summary>
    public required string ServerName { get; init; }

    /// <summary>Ключ источника шестнадцатеричной строкой: по нему клиент расшифрует билет.</summary>
    /// <remarks>Ключ является секретом до отправки клиенту: в журнал не записывать.</remarks>
    public required string SourceKey { get; init; }

    /// <summary>Записывает ответ в поток, собирая тело структуры через заданную фабрику.</summary>
    public void Write(IStreamWriter writer, IStreamFactory streams)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(streams);

        // Тело собирается отдельно, чтобы записать его длину в заголовке рамки.
        var content = streams.CreateWriter(writer.Settings);
        content.WritePid(Pid);
        content.WriteBuffer(Ticket);
        content.WriteStationUrl(ServiceNodeUrl);
        content.WriteDateTime(ServerTime);
        content.WriteString(ServerName);
        content.WriteString(SourceKey);

        writer.WriteU8(StructureVersion);
        writer.WriteBuffer(content.Bytes.Span);
    }
}
