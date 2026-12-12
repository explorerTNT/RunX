using RunX.Protocol.Domain;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Результат чтения ответа на клиенте: что сервер прислал на запрос.
/// </summary>
internal sealed class CallResult
{
    /// <summary>Номера пакетов, подтверждённые сервером, в порядке поступления.</summary>
    public IReadOnlyList<ushort> Acks { get; set; } = [];

    /// <summary>Пакеты DATA ответа в порядке получения: фрагменты сообщения.</summary>
    public IReadOnlyList<PrudpPacket> Fragments { get; set; } = [];

    /// <summary>Разобранный ответ или null, если тела не было.</summary>
    public RmcMessage? Response { get; set; }

    /// <summary>Ошибка разбора тела ответа или null.</summary>
    public Exception? ParseError { get; set; }

    /// <summary>Пришло ли хотя бы одно подтверждение.</summary>
    public bool Acked => Acks.Count > 0;
}
