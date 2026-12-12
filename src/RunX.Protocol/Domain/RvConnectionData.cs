using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Данные подключения (RVConnectionData): адрес защищённой точки, специальные протоколы,
/// специальная станция и серверное время. Сообщаются клиенту в ответе Login и LoginEx.
/// </summary>
public sealed class RvConnectionData : IStructure
{
    /// <summary>Версия уровня структуры.</summary>
    public const byte StructureVersion = 1;

    private readonly IReadOnlyList<StructureLevel> _levels;

    /// <summary>Создаёт пустые данные подключения: поля задаются при создании объекта.</summary>
    public RvConnectionData()
    {
        _levels =
        [
            new StructureLevel { Version = StructureVersion, Save = Save },
        ];
    }

    /// <summary>Адрес защищённой точки, главная станция.</summary>
    public required StationUrl MainStation { get; init; }

    /// <summary>Список специальных протоколов.</summary>
    public IReadOnlyList<byte> SpecialProtocols { get; init; } = [];

    /// <summary>Специальная станция.</summary>
    public required StationUrl SpecialStation { get; init; }

    /// <summary>Серверное время.</summary>
    public required NexDateTime ServerTime { get; init; }

    /// <inheritdoc />
    public IReadOnlyList<StructureLevel> Levels => _levels;

    // Записывает собственные поля уровня.
    private void Save(IStreamWriter writer)
    {
        writer.WriteStationUrl(MainStation);
        writer.WriteList(SpecialProtocols, static (output, value) => output.WriteU8(value));
        writer.WriteStationUrl(SpecialStation);
        writer.WriteDateTime(ServerTime);
    }
}
