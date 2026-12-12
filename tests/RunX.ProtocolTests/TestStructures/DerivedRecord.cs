using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestStructures;

/// <summary>
/// Собственная двухуровневая структура для проверки рамки уровней.
/// Базовый уровень (версия 0): u32 Number, String Name.
/// Производный уровень (версия 2): PID Owner, Bool Active.
/// </summary>
internal sealed class DerivedRecord : IStructure
{
    private readonly IReadOnlyList<StructureLevel> _levels;

    public DerivedRecord()
    {
        _levels = new StructureLevel[]
        {
            new()
            {
                Version = 0,
                Save = output =>
                {
                    output.WriteU32(Number);
                    output.WriteString(Name);
                },
                Load = input =>
                {
                    Number = input.ReadU32();
                    Name = input.ReadString();
                },
            },
            new()
            {
                Version = 2,
                Save = output =>
                {
                    output.WritePid(Owner);
                    output.WriteBool(Active);
                },
                Load = input =>
                {
                    Owner = input.ReadPid();
                    Active = input.ReadBool();
                },
            },
        };
    }

    public uint Number { get; set; }

    public string Name { get; set; } = string.Empty;

    public ulong Owner { get; set; }

    public bool Active { get; set; }

    public IReadOnlyList<StructureLevel> Levels => _levels;
}
