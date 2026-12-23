using RunX.Npln.Domain;

namespace RunX.NplnTests.Schedule;

/// <summary>
/// Проверка ротации по проверкам игры: отказ любого вида означает отказ всего набора,
/// поэтому каждое замечание относится ко всей ротации и называет место.
/// </summary>
public sealed class RotationRulesTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 23, 10, 30, 0, TimeSpan.Zero);

    private static readonly RotationGenerator Generator = new();

    [Fact]
    public void Problems_ForGeneratedRotation_AreEmpty()
    {
        var rotation = Generator.Generate(At, TimeSpan.FromDays(2));
        Assert.Empty(RotationRules.Problems(rotation, At));
        Assert.Empty(RotationRules.Problems(rotation, At.AddDays(1)));
    }

    [Fact]
    public void Problems_ForRotationThatWouldBreakTheSet_NamesTheOffendingEntry()
    {
        var cases = new (string Name, Func<Rotation> Broken, string Expected)[]
        {
            ("coop shifted to the future", () => Good() with { Coop = Move(Good().Coop, TimeSpan.FromDays(400)) }, "coop: нет смены"),
            ("season missing", () => Good() with { Seasons = Array.Empty<SeasonRotationWindow>() }, "season: пусто"),
            ("vs windows overlap", OverlapVs, "раньше, чем заканчивается"),
            ("gap between vs windows", GapVs, "между ними нет расписания"),
            ("window ends before it starts", ReverseCoop, "не позже начала"),
            ("rotation about to run out", () => Generator.Generate(At - TimeSpan.FromDays(6) - TimeSpan.FromHours(12), TimeSpan.FromDays(7)), "заканчивается"),
            ("regular stage count", () => ReplaceVs(slot => slot with { RegularStages = new[] { 1 } }), "стадий 1"),
            ("ranked plays turf war", () => ReplaceVs(slot => WithRule(slot, VsRotationSlot.XBattle, 0)), "вне 1..4"),
            ("ranked rules repeat", () => ReplaceVs(slot => WithRule(slot, VsRotationSlot.XBattle, slot[VsRotationSlot.League].Rule)), "повторяется"),
            ("unknown vs stage", () => ReplaceVs(slot => WithStages(slot, new[] { 27, 3 })), "отсутствует в таблице игры"),
            ("unknown coop stage", () => ReplaceCoop(shift => shift with { Stage = 3 }), "отсутствует в таблице кооператива"),
            ("unknown reward gear", () => ReplaceCoop(shift => shift with { RewardType = "Head", RewardGearId = 21006 }), "отсутствует в таблице снаряжения"),
            ("weapon that does not exist", () => ReplaceCoop(shift => shift with { KumaWeapon = 0 }), "не существует"),
            ("season outside the table", () => Good() with { Seasons = Good().Seasons.Select(season => season with { SeasonId = 10 }).ToArray() }, "вне таблицы сезонов"),
            ("league event without type", () => Good() with { League = new[] { League("event") with { EventTypeId = string.Empty } } }, "EventTypeId обязателен"),
            ("league rule outside 0..5", () => Good() with { League = new[] { League("event") with { Rule = 6 } } }, "вне 0..5"),
            ("two league events at once", () => Good() with { League = new[] { League("first"), League("second") } }, "пересекаются"),
        };

        foreach (var (name, broken, expected) in cases)
        {
            var problems = RotationRules.Problems(broken(), At);
            Assert.True(problems.Any(problem => problem.Contains(expected, StringComparison.Ordinal)), $"{name}: {string.Join("; ", problems)}");
        }
    }

    [Fact]
    public void Problems_ForWellFormedLeagueEvents_AreEmpty()
    {
        var later = new RotationWindow(At.AddDays(3), At.AddDays(4));
        var rotation = Good() with { League = new[] { League("first"), League("later") with { Window = later, Slots = new[] { later } } } };
        Assert.Empty(RotationRules.Problems(rotation, At));
    }

    private static Rotation Good() => Generator.Generate(At, TimeSpan.FromDays(7));

    private static IReadOnlyList<CoopRotationShift> Move(IReadOnlyList<CoopRotationShift> shifts, TimeSpan by) =>
        shifts.Select(shift => shift with { Window = new RotationWindow(shift.Window.Start + by, shift.Window.End + by) }).ToArray();

    private static VsRotationSlot WithRule(VsRotationSlot slot, int ladder, int rule)
    {
        var ranked = slot.Ranked.ToArray();
        ranked[ladder] = ranked[ladder] with { Rule = rule };
        return slot with { Ranked = ranked };
    }

    private static VsRotationSlot WithStages(VsRotationSlot slot, int[] stages)
    {
        var ranked = slot.Ranked.ToArray();
        ranked[0] = ranked[0] with { Stages = stages };
        return slot with { Ranked = ranked };
    }

    private static Rotation OverlapVs()
    {
        var rotation = Good();
        var slots = rotation.Vs.ToArray();
        slots[1] = slots[1] with { Window = new RotationWindow(slots[0].Window.End - TimeSpan.FromMinutes(5), slots[1].Window.End) };
        return rotation with { Vs = slots };
    }

    private static Rotation GapVs()
    {
        var rotation = Good();
        var slots = rotation.Vs.ToArray();
        slots[1] = slots[1] with { Window = new RotationWindow(slots[1].Window.Start + TimeSpan.FromMinutes(5), slots[1].Window.End + TimeSpan.FromMinutes(5)) };
        return rotation with { Vs = slots };
    }

    private static Rotation ReverseCoop()
    {
        var rotation = Good();
        var shifts = rotation.Coop.ToArray();
        shifts[0] = shifts[0] with { Window = new RotationWindow(shifts[0].Window.End, shifts[0].Window.Start) };
        return rotation with { Coop = shifts };
    }

    private static Rotation ReplaceVs(Func<VsRotationSlot, VsRotationSlot> replace)
    {
        var rotation = Good();
        var slots = rotation.Vs.ToArray();
        slots[3] = replace(slots[3]);
        return rotation with { Vs = slots };
    }

    private static Rotation ReplaceCoop(Func<CoopRotationShift, CoopRotationShift> replace)
    {
        var rotation = Good();
        var shifts = rotation.Coop.ToArray();
        shifts[0] = replace(shifts[0]);
        return rotation with { Coop = shifts };
    }

    private static LeagueRotationEvent League(string id) =>
        new(id, "runx-challenge", 1, new[] { 5, 12 }, new RotationWindow(At - TimeSpan.FromHours(1), At.AddHours(5)), new[] { new RotationWindow(At - TimeSpan.FromHours(1), At.AddHours(5)) });
}
