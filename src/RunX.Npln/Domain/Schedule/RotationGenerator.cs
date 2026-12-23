using System.Buffers.Binary;
using System.Security.Cryptography;

namespace RunX.Npln.Domain;

/// <summary>
/// Генератор ротации. Ротация это данные, а не код Nintendo: содержимое каждого окна выводится из времени его начала,
/// поэтому продление ротации не меняет уже опубликованные окна, а один момент всегда даёт один и тот же набор.
/// Все виды строятся от одного якорного момента и не могут разойтись о настоящем.
/// </summary>
public sealed class RotationGenerator
{
    /// <summary>Смена кооператива длится сутки и начинается в полночь UTC.</summary>
    public static readonly TimeSpan CoopShiftLength = TimeSpan.FromHours(24);

    /// <summary>Сезон длится 90 суток от отсчёта эпохи сезонов.</summary>
    public static readonly TimeSpan SeasonLength = TimeSpan.FromDays(90);

    private static readonly DateTimeOffset SeasonEpoch = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly string[] CoopRewardTypes = { "Head", "Clothes", "Shoes" };

    private static readonly long[] RandomWeapons = { RotationTables.RandomWeapon, RotationTables.RandomWeapon, RotationTables.RandomWeapon, RotationTables.RandomWeapon };

    /// <summary>Строит согласованный набор от момента anchor на horizon вперёд.</summary>
    public Rotation Generate(DateTimeOffset anchor, TimeSpan horizon)
    {
        anchor = anchor.ToUniversalTime();
        var slotLength = RankedRuleOrder.SlotLength;
        var slots = new List<VsRotationSlot>();
        for (var start = Floor(anchor - slotLength * RotationTables.MaxVsSchedules, slotLength); start < Ceiling(anchor + horizon, slotLength); start += slotLength)
        {
            slots.Add(BuildSlot(start));
        }

        var shifts = new List<CoopRotationShift>();
        for (var start = Floor(anchor - CoopShiftLength * 2, CoopShiftLength); start < Ceiling(anchor + horizon, CoopShiftLength); start += CoopShiftLength)
        {
            shifts.Add(BuildShift(start));
        }

        var seasons = new List<SeasonRotationWindow>();
        for (var index = SeasonIndex(anchor) - 1; index <= SeasonIndex(anchor + horizon); index++)
        {
            seasons.Add(BuildSeason(index));
        }

        return new Rotation("runx-" + anchor.ToUnixTimeSeconds(), anchor, slots, shifts, seasons, Array.Empty<LeagueRotationEvent>());
    }

    /// <summary>Слот versus: стадии каждого режима выбираются из номера слота, правила из времени его начала.</summary>
    private static VsRotationSlot BuildSlot(DateTimeOffset start)
    {
        var index = start.ToUnixTimeSeconds() / (long)RankedRuleOrder.SlotLength.TotalSeconds;
        var rules = RankedRuleOrder.ForSlot(start);
        var regular = PickStages(index, VsRotationSlot.RankedModeCount + 1);
        var ranked = new[]
        {
            new ModeRotation(rules[0], PickStages(index, VsRotationSlot.BankaraSeries + 1)),
            new ModeRotation(rules[1], PickStages(index, VsRotationSlot.BankaraOpen + 1)),
            new ModeRotation(rules[2], PickStages(index, VsRotationSlot.XBattle + 1)),
            new ModeRotation(rules[3], PickStages(index, VsRotationSlot.League + 1)),
        };
        return new VsRotationSlot(new RotationWindow(start, start + RankedRuleOrder.SlotLength), regular, ranked);
    }

    /// <summary>Смена кооператива: стадия и награда меняются от номера суток.</summary>
    private static CoopRotationShift BuildShift(DateTimeOffset start)
    {
        var day = FloorDiv(start.UtcTicks - DateTimeOffset.UnixEpoch.UtcTicks, CoopShiftLength.Ticks);
        var stages = RotationTables.CoopStages;
        var rewardType = CoopRewardTypes[(int)Mod(day, CoopRewardTypes.Length)];
        return new CoopRotationShift(
            new RotationWindow(start, start + CoopShiftLength),
            stages[(int)Mod(day, stages.Count)],
            RotationTables.CoopBoss,
            RandomWeapons,
            RotationTables.RandomWeapon,
            rewardType,
            RotationTables.CoopRewardAt(rewardType, (int)(day / CoopRewardTypes.Length)));
    }

    /// <summary>Остаток по модулю, неотрицательный и для отрицательных чисел.</summary>
    private static long Mod(long value, int divisor) => ((value % divisor) + divisor) % divisor;

    private static SeasonRotationWindow BuildSeason(int index)
    {
        var start = SeasonEpoch.AddTicks(index * SeasonLength.Ticks);
        var seasons = RotationTables.SeasonsCount;
        return new SeasonRotationWindow(new RotationWindow(start, start + SeasonLength), ((index % seasons) + seasons) % seasons);
    }

    /// <summary>Две разные стадии versus из номера слота и соли режима. Хеш из стандартной библиотеки, не криптография.</summary>
    private static int[] PickStages(long slotIndex, byte salt)
    {
        Span<byte> input = stackalloc byte[9];
        BinaryPrimitives.WriteInt64LittleEndian(input, slotIndex);
        input[8] = salt;
        var hash = SHA256.HashData(input);
        var count = RotationTables.VsStageCount;
        var first = hash[0] % count;
        var second = hash[1] % (count - 1);
        if (second >= first)
        {
            second++;
        }

        return new[] { first + 1, second + 1 };
    }

    private static int SeasonIndex(DateTimeOffset at) => (int)FloorDiv(at.UtcTicks - SeasonEpoch.UtcTicks, SeasonLength.Ticks);

    private static long FloorDiv(long value, long divisor)
    {
        var quotient = Math.DivRem(value, divisor, out var remainder);
        return remainder < 0 ? quotient - 1 : quotient;
    }

    /// <summary>Начало шага, в котором находится момент.</summary>
    private static DateTimeOffset Floor(DateTimeOffset at, TimeSpan step) =>
        DateTimeOffset.UnixEpoch.AddTicks(FloorDiv(at.UtcTicks - DateTimeOffset.UnixEpoch.UtcTicks, step.Ticks) * step.Ticks);

    /// <summary>Начало первого шага после момента.</summary>
    private static DateTimeOffset Ceiling(DateTimeOffset at, TimeSpan step) =>
        DateTimeOffset.UnixEpoch.AddTicks(-FloorDiv(-(at.UtcTicks - DateTimeOffset.UnixEpoch.UtcTicks), step.Ticks) * step.Ticks);
}
