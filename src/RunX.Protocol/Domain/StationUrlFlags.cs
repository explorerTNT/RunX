namespace RunX.Protocol.Domain;

/// <summary>
/// Флаги типа станции в параметре type адреса станции.
/// </summary>
[Flags]
public enum StationUrlFlags : byte
{
    /// <summary>Флаги не установлены.</summary>
    None = 0,

    /// <summary>Станция за NAT.</summary>
    BehindNat = 0x01,

    /// <summary>Станция публичная.</summary>
    Public = 0x02,
}
