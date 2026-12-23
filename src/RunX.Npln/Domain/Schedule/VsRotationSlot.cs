namespace RunX.Npln.Domain;

/// <summary>
/// Слот versus-ротации: обычная битва и четыре ранговые лестницы, которые идут одновременно.
/// Игра требует в каждой записи Bankara и X правило 1..4 и ровно две стадии, обычной битве нужны две стадии.
/// </summary>
public sealed record VsRotationSlot(RotationWindow Window, IReadOnlyList<int> RegularStages, IReadOnlyList<ModeRotation> Ranked)
{
    /// <summary>Позиции лестниц в списке Ranked: серия Анархии, открытая Анархия, X и Лига.</summary>
    public const int BankaraSeries = 0;

    public const int BankaraOpen = 1;

    public const int XBattle = 2;

    public const int League = 3;

    /// <summary>Ранговых лестниц четыре, и правила в них в одном слоте всегда разные.</summary>
    public const int RankedModeCount = 4;

    public ModeRotation this[int ladder] => Ranked[ladder];
}
