using Google.Protobuf.WellKnownTypes;
using RunX.Npln.Adapters;
using RunX.Npln.Domain;

namespace RunX.NplnTests.Schedule;

/// <summary>Сборка сообщений расписания: имена ресурсов и поля, которые разбирает игра.</summary>
public sealed class ScheduleMessagesTests
{
    private const string Target = "tenants/t-dce9377b-lp1/targets/default";

    private static readonly DateTimeOffset At = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void VsSlot_NamesResourceUnderTarget_AndCarriesEveryLadder()
    {
        var slot = new RotationGenerator().Generate(At, TimeSpan.FromDays(1)).VsSlotAt(At)!;

        var message = ScheduleMessages.VsSlot(slot, Target, "runx-1");

        Assert.Equal(Target + "/vsSchedules/20261223100000", message.Name);
        Assert.Equal(Timestamp.FromDateTimeOffset(At), message.StartTime);
        Assert.Equal(Timestamp.FromDateTimeOffset(At.AddHours(2)), message.EndTime);
        Assert.Equal("runx-1", message.ScheduleSetId);
        Assert.Equal(slot.RegularStages, message.RegularSettings.Stages);
        Assert.Equal(slot[VsRotationSlot.BankaraSeries].Rule, message.BankaraSettings[0].Rule);
        Assert.Equal(slot[VsRotationSlot.BankaraOpen].Stages, message.BankaraSettings[1].Stages);
        Assert.Equal(slot[VsRotationSlot.XBattle].Rule, message.XSettings.Rule);
        Assert.Equal(slot[VsRotationSlot.League].Stages, message.LeagueSettings.Stages);
    }

    [Fact]
    public void CoopShift_SetsShiftIdAsStartAndNormalSettings()
    {
        var shift = new CoopRotationShift(new RotationWindow(At, At.AddHours(24)), 7, RotationTables.CoopBoss, new long[] { -1, 10, -1, 20 }, -1, "Shoes", 21005);

        var message = ScheduleMessages.CoopShift(shift, Target, "runx-1");

        Assert.Equal(Target + "/coopSchedules/20261223100000", message.Name);
        Assert.Equal("20261223100000", message.ShiftId);
        Assert.Equal(message.StartTime, message.Timestamp);
        Assert.Equal("runx-1", message.ScheduleSetId);
        Assert.Null(message.BigRun);
        Assert.Null(message.TeamContest);
        Assert.Equal(7, message.Normal.Stage);
        Assert.Equal(RotationTables.CoopBoss, message.Normal.Boss);
        Assert.Equal(new long[] { -1, 10, -1, 20 }, message.Normal.MainWeapons);
        Assert.Equal(-1, message.Normal.KumaWeapon);
        Assert.Equal("Shoes", message.Normal.RewardType);
        Assert.Equal(21005, message.Normal.RewardGearId);
    }

    [Fact]
    public void LeagueEvent_PutsEventTypeInAttributes_AndNumbersSlotsFromOne()
    {
        var window = new RotationWindow(At, At.AddHours(6));
        LeagueRotationEvent entry = new("runx-event", "challenge-type", 2, new[] { 3, 9 }, window, new[] { window, new RotationWindow(At.AddHours(6), At.AddHours(8)) })
        {
            Url = "https://example.test/event",
        };

        var message = ScheduleMessages.LeagueEvent(entry, Target, "runx-1");

        Assert.Equal(Target + "/leagueSchedules/runx-event", message.Name);
        Assert.Equal("challenge-type", message.Attributes.Fields["EventTypeId"].StringValue);
        Assert.Equal("https://example.test/event", message.Attributes.Fields["Url"].StringValue);
        Assert.False(message.Attributes.Fields.ContainsKey("UrlForQr"));
        Assert.Equal(2, message.Rule);
        Assert.Equal(new[] { 3, 9 }, message.Stages);
        Assert.Equal("runx-1", message.ScheduleSetId);
        Assert.Equal(new[] { Target + "/leagueSchedules/runx-event/slots/1", Target + "/leagueSchedules/runx-event/slots/2" }, message.Slots.Select(slot => slot.Name));
        Assert.Equal(Timestamp.FromDateTimeOffset(At.AddHours(6)), message.Slots[1].StartTime);
    }
}
