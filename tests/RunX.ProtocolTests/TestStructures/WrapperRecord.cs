using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestStructures;

/// <summary>
/// Собственная структура, вложенная в другую структуру: один уровень с вложенной структурой
/// <see cref="DerivedRecord"/>, списком u16 и целым u8.
/// </summary>
internal sealed class WrapperRecord : IStructure
{
    private readonly IReadOnlyList<StructureLevel> _levels;

    public WrapperRecord()
    {
        _levels = new StructureLevel[]
        {
            new()
            {
                Save = output =>
                {
                    output.WriteStructure(Inner);
                    output.WriteList(Tags, static (writer, tag) => writer.WriteU16(tag));
                    output.WriteU8(Flags);
                },
                Load = input =>
                {
                    input.ReadStructure(Inner);
                    Tags = input.ReadList(static reader => reader.ReadU16());
                    Flags = input.ReadU8();
                },
            },
        };
    }

    public DerivedRecord Inner { get; set; } = new();

    public List<ushort> Tags { get; set; } = [];

    public byte Flags { get; set; }

    public IReadOnlyList<StructureLevel> Levels => _levels;
}
