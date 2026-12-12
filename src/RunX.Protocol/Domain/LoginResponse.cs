using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Ответ Login и LoginEx в плоской раскладке: код результата, PID пользователя, билет,
/// данные подключения, имя сервера и ключ источника. Отказ входа тоже записывается этим
/// ответом: код результата получает бит ошибки, билет пуст.
/// </summary>
public sealed class LoginResponse
{
    /// <summary>
    /// Версия NEX, начиная с которой ответ содержит ключ источника: в NEX 4 клиент ждёт его.
    /// </summary>
    public const int SourceKeyMinNexVersion = 40000;

    /// <summary>
    /// Код результата: <see cref="ResultCodes.CoreSuccess"/> при выданном билете или код отказа
    /// с битом ошибки (<see cref="NexResult.ErrorMask"/>).
    /// </summary>
    public required uint Result { get; init; }

    /// <summary>PID пользователя. Ноль при отказе.</summary>
    public ulong Pid { get; init; }

    /// <summary>Билет клиента, зашифрованный ключом источника. Пуст при отказе.</summary>
    public required byte[] Ticket { get; init; }

    /// <summary>Данные подключения.</summary>
    public required RvConnectionData ConnectionData { get; init; }

    /// <summary>Имя сервера (строка возврата).</summary>
    public required string ServerName { get; init; }

    /// <summary>Ключ источника шестнадцатеричной строкой: по нему клиент расшифрует билет.</summary>
    /// <remarks>Ключ является секретом до отправки клиенту: в журнал не записывать.</remarks>
    public required string SourceKey { get; init; }

    /// <summary>Записывает ответ в поток.</summary>
    public void Write(IStreamWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);

        writer.WriteResult(Result);
        writer.WritePid(Pid);
        writer.WriteBuffer(Ticket);
        writer.WriteStructure(ConnectionData);
        writer.WriteString(ServerName);
        if (writer.Settings.NexVersion >= SourceKeyMinNexVersion)
        {
            writer.WriteString(SourceKey);
        }
    }
}
