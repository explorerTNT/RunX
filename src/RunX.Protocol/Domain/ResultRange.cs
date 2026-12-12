using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Окно постраничной выборки (смещение и размер), которое используется в запросах списков.
/// </summary>
public sealed class ResultRange : IStructure
{
    private readonly IReadOnlyList<StructureLevel> _levels;

    /// <summary>Создаёт пустое окно.</summary>
    public ResultRange()
    {
        _levels = new StructureLevel[]
        {
            new()
            {
                Save = output =>
                {
                    output.WriteU32(Offset);
                    output.WriteU32(Size);
                },
                Load = input =>
                {
                    Offset = input.ReadU32();
                    Size = input.ReadU32();
                },
            },
        };
    }

    /// <summary>Смещение окна.</summary>
    public uint Offset { get; set; }

    /// <summary>Размер окна.</summary>
    public uint Size { get; set; }

    /// <inheritdoc />
    public IReadOnlyList<StructureLevel> Levels => _levels;
}
