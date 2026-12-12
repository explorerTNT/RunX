using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestStructures;

/// <summary>
/// Собственная структура с тремя уровнями, где средний уровень не имеет ни записи, ни чтения:
/// на линии это пустое тело [u8 версия][u32 длина 0].
/// Крайние уровни содержат по одному u8.
/// </summary>
internal sealed class RecordWithEmptyLevel : IStructure
{
    private readonly IReadOnlyList<StructureLevel> _levels;

    public RecordWithEmptyLevel()
    {
        _levels = new StructureLevel[]
        {
            new()
            {
                Save = output => output.WriteU8(First),
                Load = input => First = input.ReadU8(),
            },
            new() { Version = 9 },
            new()
            {
                Version = 3,
                Save = output => output.WriteU8(Last),
                Load = input => Last = input.ReadU8(),
            },
        };
    }

    public byte First { get; set; }

    public byte Last { get; set; }

    public IReadOnlyList<StructureLevel> Levels => _levels;
}
