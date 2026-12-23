namespace RunX.Npln.Domain;

/// <summary>
/// Смена кооператива (Salmon Run). Оружие -1 игра понимает как случайное.
/// Награда смены обязана называть существующее снаряжение, иначе холл показывает ошибку связи без кода.
/// </summary>
public sealed record CoopRotationShift(
    RotationWindow Window,
    int Stage,
    string Boss,
    IReadOnlyList<long> MainWeapons,
    int KumaWeapon,
    string RewardType,
    int RewardGearId)
{
    /// <summary>Идентификатор смены: время начала в виде YYYYMMDDhhmmss.</summary>
    public string ShiftId => Window.Stamp;
}
