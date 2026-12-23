using RunX.Npln.Domain;

namespace RunX.NplnTests.Schedule;

/// <summary>Генератор ротации: набор, который игра принимает, и его неизменность при продлении.</summary>
public sealed class RotationGeneratorTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 23, 10, 30, 0, TimeSpan.Zero);

    private static readonly RotationGenerator Generator = new();

    [Fact]
    public void Generate_AtBoundaryAnchors_PassesRulesAndReachesHorizon()
    {
        DateTimeOffset[] anchors =
        [
            new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new(2028, 2, 29, 23, 59, 59, TimeSpan.Zero),
            new(2026, 12, 31, 16, 0, 0, TimeSpan.Zero),
            DateTimeOffset.FromUnixTimeSeconds(0),
            DateTimeOffset.UtcNow,
        ];
        foreach (var anchor in anchors)
        {
            var rotation = Generator.Generate(anchor, TimeSpan.FromDays(30));
            Assert.Empty(RotationRules.Problems(rotation, anchor));
            Assert.True(rotation.Vs.Count >= 12 * 30);
            Assert.True(rotation.ValidUntil >= anchor + TimeSpan.FromDays(30));
            Assert.True(rotation.Vs[0].Window.Start <= anchor - TimeSpan.FromHours(22));
        }
    }

    [Fact]
    public void Generate_SameAnchor_GivesSameRotation()
    {
        var first = Generator.Generate(At, TimeSpan.FromDays(3));
        var second = Generator.Generate(At, TimeSpan.FromDays(3));
        Assert.Equal(first.SetId, second.SetId);
        Assert.Equal(first.Vs.Select(VsSignature), second.Vs.Select(VsSignature));
        Assert.Equal(first.Coop.Select(CoopSignature), second.Coop.Select(CoopSignature));
        Assert.Equal(first.Seasons.Select(SeasonSignature), second.Seasons.Select(SeasonSignature));
        Assert.Empty(first.League);
    }

    [Fact]
    public void Generate_LaterAnchor_KeepsAlreadyPublishedWindows()
    {
        var first = Generator.Generate(At, TimeSpan.FromDays(30));
        var later = Generator.Generate(At.AddDays(10), TimeSpan.FromDays(30));
        Assert.NotEqual(first.SetId, later.SetId);
        Assert.Equal(
            first.Vs.Where(slot => slot.Window.Start >= later.Vs[0].Window.Start).Select(VsSignature),
            later.Vs.Where(slot => slot.Window.Start < first.ValidUntil).Select(VsSignature));
        Assert.Equal(
            first.Coop.Where(shift => shift.Window.Start >= later.Coop[0].Window.Start).Select(CoopSignature),
            later.Coop.Where(shift => shift.Window.Start < first.ValidUntil).Select(CoopSignature));
        Assert.Equal(
            first.Seasons.Select(SeasonSignature).Intersect(later.Seasons.Select(SeasonSignature)).Count(),
            first.Seasons.Count(season => season.Window.End > later.Seasons[0].Window.Start));
    }

    [Fact]
    public void Generate_RankedRulesAreFourDistinctRulesAndStagesAreKnown()
    {
        var rotation = Generator.Generate(At, TimeSpan.FromDays(7));
        var allRules = new HashSet<int>();
        var allStages = new HashSet<int>();
        foreach (var slot in rotation.Vs)
        {
            var rules = slot.Ranked.Select(mode => mode.Rule).ToArray();
            Assert.Equal(4, rules.Length);
            Assert.Equal(4, rules.Distinct().Count());
            allRules.UnionWith(rules);
            foreach (var stages in slot.Ranked.Select(mode => mode.Stages).Append(slot.RegularStages))
            {
                Assert.Equal(2, stages.Count);
                Assert.Equal(2, stages.Distinct().Count());
                allStages.UnionWith(stages);
            }
        }

        Assert.Equal(Enumerable.Range(1, 4), allRules.OrderBy(rule => rule));
        Assert.Equal(Enumerable.Range(1, 26), allStages.OrderBy(stage => stage));
    }

    [Fact]
    public void Generate_CoopShiftsRotateKnownStagesAndKnownRewards()
    {
        var rotation = Generator.Generate(At, TimeSpan.FromDays(60));
        var stages = new HashSet<int>();
        var rewards = new HashSet<string>();
        foreach (var shift in rotation.Coop)
        {
            stages.Add(shift.Stage);
            rewards.Add(shift.RewardType);
            Assert.Equal(shift.Window.Start.ToString("yyyyMMddHHmmss"), shift.ShiftId);
            Assert.Equal(TimeSpan.FromHours(24), shift.Window.Length);
            Assert.Equal(new[] { -1L, -1L, -1L, -1L }, shift.MainWeapons);
            Assert.Equal(-1, shift.KumaWeapon);
            Assert.NotEqual(0, shift.RewardGearId);
        }

        Assert.Equal(new[] { 1, 2, 4, 6, 7, 8, 9 }, stages.OrderBy(stage => stage));
        Assert.Equal(new[] { "Clothes", "Head", "Shoes" }, rewards.OrderBy(type => type, StringComparer.Ordinal));
    }

    [Fact]
    public void Generate_SeasonsAreContiguousAndFromGameTable()
    {
        var rotation = Generator.Generate(At, TimeSpan.FromDays(30));
        Assert.True(rotation.Seasons.Count >= 2);
        for (var i = 1; i < rotation.Seasons.Count; i++)
        {
            Assert.Equal(rotation.Seasons[i - 1].Window.End, rotation.Seasons[i].Window.Start);
        }

        Assert.All(rotation.Seasons, season => Assert.InRange(season.SeasonId, 0, 9));
        Assert.NotNull(rotation.SeasonAt(At));
    }

    private static string VsSignature(VsRotationSlot slot) =>
        slot.Window.Stamp + " " + string.Join(",", slot.Ranked.Select(mode => mode.Rule + ":" + string.Join(".", mode.Stages))) + " " + string.Join(".", slot.RegularStages);

    private static string CoopSignature(CoopRotationShift shift) => shift.Window.Stamp + " " + shift.Stage + " " + shift.RewardType + shift.RewardGearId;

    private static string SeasonSignature(SeasonRotationWindow season) => season.Window.Stamp + " " + season.SeasonId;
}
