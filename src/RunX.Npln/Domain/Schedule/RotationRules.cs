using System.Text;

namespace RunX.Npln.Domain;

/// <summary>
/// Проверка ротации по тому, что принимает игра. Отказ любого вида означает отказ всего набора,
/// поэтому замечания относятся ко всей ротации, а не к отдельному окну.
/// </summary>
public static class RotationRules
{
    /// <summary>Ротация обязана быть определена хотя бы на сутки вперёд: игре нужны текущее окно и два следующих.</summary>
    public static readonly TimeSpan MinAhead = TimeSpan.FromHours(24);

    private const int MaxLeagueRule = 5;

    private const int MaxLeagueSlots = 6;

    private const int MaxEventTypeIdBytes = 64;

    private const int MaxLeagueUrlBytes = 256;

    /// <summary>Замечания к ротации в момент at; пусто, если её можно отдавать игре.</summary>
    public static IReadOnlyList<string> Problems(Rotation rotation, DateTimeOffset at)
    {
        var problems = new List<string>();
        CheckChain("vs", rotation.Vs.Select(slot => slot.Window).ToArray(), problems);
        CheckChain("coop", rotation.Coop.Select(shift => shift.Window).ToArray(), problems);
        CheckChain("season", rotation.Seasons.Select(season => season.Window).ToArray(), problems);
        for (var i = 0; i < rotation.Vs.Count; i++)
        {
            CheckVsSlot($"vs[{i}]", rotation.Vs[i], problems);
        }

        for (var i = 0; i < rotation.Coop.Count; i++)
        {
            CheckCoopShift($"coop[{i}]", rotation.Coop[i], problems);
        }

        for (var i = 0; i < rotation.Seasons.Count; i++)
        {
            if (!RotationTables.IsSeason(rotation.Seasons[i].SeasonId))
            {
                problems.Add($"season[{i}]: идентификатор {rotation.Seasons[i].SeasonId} вне таблицы сезонов 0..9");
            }
        }

        for (var i = 0; i < rotation.League.Count; i++)
        {
            CheckLeagueEvent($"league[{i}]", rotation.League[i], problems);
            for (var j = i + 1; j < rotation.League.Count; j++)
            {
                if (rotation.League[i].Window.Overlaps(rotation.League[j].Window))
                {
                    problems.Add($"league[{i}] и league[{j}]: события пересекаются, одновременно идёт не более одного");
                }
            }
        }

        if (rotation.VsSlotAt(at) is null)
        {
            problems.Add($"vs: нет окна, покрывающего {Format(at)}");
        }

        if (rotation.CoopShiftAt(at) is null)
        {
            problems.Add($"coop: нет смены, покрывающей {Format(at)}");
        }

        if (rotation.SeasonAt(at) is null)
        {
            problems.Add($"season: нет сезона, покрывающего {Format(at)}");
        }

        if (rotation.ValidUntil - at < MinAhead)
        {
            problems.Add($"ротация заканчивается {Format(rotation.ValidUntil)}, а определена она должна быть хотя бы до {Format(at + MinAhead)}");
        }

        return problems;
    }

    private static void CheckChain(string kind, IReadOnlyList<RotationWindow> windows, List<string> problems)
    {
        if (windows.Count == 0)
        {
            problems.Add($"{kind}: пусто, а каждый вид расписания обязан присутствовать");
            return;
        }

        for (var i = 0; i < windows.Count; i++)
        {
            var label = $"{kind}[{i}]";
            if (!windows[i].IsOrdered)
            {
                problems.Add($"{label}: конец {Format(windows[i].End)} не позже начала {Format(windows[i].Start)}");
            }

            if (i == 0)
            {
                continue;
            }

            if (windows[i].Start < windows[i - 1].End)
            {
                problems.Add($"{label}: начинается {Format(windows[i].Start)} раньше, чем заканчивается {kind}[{i - 1}] {Format(windows[i - 1].End)}");
            }
            else if (windows[i].Start > windows[i - 1].End)
            {
                problems.Add($"{label}: начинается {Format(windows[i].Start)} позже, чем заканчивается {kind}[{i - 1}] {Format(windows[i - 1].End)}, между ними нет расписания");
            }
        }
    }

    private static void CheckVsSlot(string label, VsRotationSlot slot, List<string> problems)
    {
        CheckStages($"{label}.regular", slot.RegularStages, RotationTables.IsVsStage, problems);
        if (slot.Ranked.Count != VsRotationSlot.RankedModeCount)
        {
            problems.Add($"{label}: ранговых режимов {slot.Ranked.Count}, а нужно {VsRotationSlot.RankedModeCount}");
            return;
        }

        var rules = new HashSet<int>();
        for (var i = 0; i < slot.Ranked.Count; i++)
        {
            var mode = slot.Ranked[i];
            CheckStages($"{label}.ranked[{i}]", mode.Stages, RotationTables.IsVsStage, problems);
            if (mode.Rule < 1 || mode.Rule > VsRotationSlot.RankedModeCount)
            {
                problems.Add($"{label}.ranked[{i}]: правило {mode.Rule} вне 1..4");
            }

            if (!rules.Add(mode.Rule))
            {
                problems.Add($"{label}.ranked[{i}]: правило {mode.Rule} повторяется в слоте");
            }
        }
    }

    private static void CheckStages(string label, IReadOnlyList<int> stages, Func<int, bool> known, List<string> problems)
    {
        if (stages.Count != 2)
        {
            problems.Add($"{label}: стадий {stages.Count}, а нужно ровно 2");
        }

        if (stages.Distinct().Count() != stages.Count)
        {
            problems.Add($"{label}: стадии повторяются");
        }

        foreach (var stage in stages)
        {
            if (!known(stage))
            {
                problems.Add($"{label}: стадия {stage} отсутствует в таблице игры");
            }
        }
    }

    private static void CheckCoopShift(string label, CoopRotationShift shift, List<string> problems)
    {
        if (!RotationTables.IsCoopStage(shift.Stage))
        {
            problems.Add($"{label}: стадия {shift.Stage} отсутствует в таблице кооператива");
        }

        if (string.IsNullOrWhiteSpace(shift.Boss))
        {
            problems.Add($"{label}: не назван босс");
        }

        if (shift.MainWeapons.Count == 0)
        {
            problems.Add($"{label}: не названо оружие");
        }

        foreach (var weapon in shift.MainWeapons)
        {
            if (weapon != RotationTables.RandomWeapon && weapon <= 0)
            {
                problems.Add($"{label}: оружие {weapon} не существует и не случайное");
            }
        }

        if (shift.KumaWeapon != RotationTables.RandomWeapon && shift.KumaWeapon <= 0)
        {
            problems.Add($"{label}: оружие Гриззко {shift.KumaWeapon} не существует и не случайное");
        }

        if (!RotationTables.IsCoopReward(shift.RewardType, shift.RewardGearId))
        {
            problems.Add($"{label}: награда {shift.RewardType} {shift.RewardGearId} отсутствует в таблице снаряжения");
        }
    }

    private static void CheckLeagueEvent(string label, LeagueRotationEvent entry, List<string> problems)
    {
        if (entry.Id.Length == 0 || entry.Id.Contains('/'))
        {
            problems.Add($"{label}: идентификатор события пуст или содержит косую черту");
        }

        if (!entry.Window.IsOrdered)
        {
            problems.Add($"{label}: событие заканчивается не позже, чем начинается");
        }

        if (entry.EventTypeId.Length == 0 || Encoding.UTF8.GetByteCount(entry.EventTypeId) > MaxEventTypeIdBytes)
        {
            problems.Add($"{label}: EventTypeId обязателен и не длиннее {MaxEventTypeIdBytes} байт");
        }

        if (Encoding.UTF8.GetByteCount(entry.Url) > MaxLeagueUrlBytes || Encoding.UTF8.GetByteCount(entry.UrlForQr) > MaxLeagueUrlBytes)
        {
            problems.Add($"{label}: адрес события не длиннее {MaxLeagueUrlBytes} байт");
        }

        if (entry.Rule < 0 || entry.Rule > MaxLeagueRule)
        {
            problems.Add($"{label}: правило {entry.Rule} вне 0..{MaxLeagueRule}");
        }

        CheckStages($"{label}.stages", entry.Stages, RotationTables.IsVsStage, problems);
        if (entry.Slots.Count is < 1 or > MaxLeagueSlots)
        {
            problems.Add($"{label}: слотов {entry.Slots.Count}, а нужно от 1 до {MaxLeagueSlots}");
            return;
        }

        for (var i = 0; i < entry.Slots.Count; i++)
        {
            var slot = entry.Slots[i];
            if (!slot.IsOrdered)
            {
                problems.Add($"{label}.slots[{i}]: слот заканчивается не позже, чем начинается");
            }

            if (i > 0 && slot.Start < entry.Slots[i - 1].End)
            {
                problems.Add($"{label}.slots[{i}]: слоты пересекаются");
            }

            if (slot.Start < entry.Window.Start || slot.End > entry.Window.End)
            {
                problems.Add($"{label}.slots[{i}]: слот выходит за окно события");
            }
        }
    }

    private static string Format(DateTimeOffset at) => at.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
}
