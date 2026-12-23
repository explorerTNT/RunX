using System.Text.RegularExpressions;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Nn.Npln.Toyohr.V1;
using ScheduleApi = Nn.Npln.Toyohr.V1.Schedule;
using RunX.Npln.Domain;

namespace RunX.NplnTests.Schedule;

/// <summary>Служба расписания глазами игры: набор, который она проверяет перед открытием холла.</summary>
public sealed class ScheduleServiceTests
{
    private const string Target = "tenants/current/targets/default";

    private static readonly Regex Segment = new("[^/]+", RegexOptions.Compiled);

    private static readonly int[] KnownCoopStages = { 1, 2, 4, 6, 7, 8, 9 };

    private static readonly int[] KnownHeadGear = Enumerable.Range(21000, 6).Concat(Enumerable.Range(21007, 17)).ToArray();

    private static readonly int[] KnownClothesGear = Enumerable.Range(21000, 7).Concat(Enumerable.Range(21008, 10)).ToArray();

    private static readonly int[] KnownShoesGear = Enumerable.Range(21001, 9).ToArray();

    [Fact]
    public async Task SelectVsSchedules_ForTenantOnly_ReturnsPlayableSetFromSlotBeforeNow()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var now = DateTimeOffset.UtcNow;
        using var call = new ScheduleApi.ScheduleClient(host.Server.CreateChannel()).SelectVsSchedulesAsync(
            new SelectVsSchedulesRequest { Target = Target, CurrentTime = Timestamp.FromDateTimeOffset(now) },
            NplnTestServer.TenantMetadata());

        Assert.Equal("Unary", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var response = await call;

        // Игра хранит не более 12 расписаний VS и требует не меньше 5.
        Assert.InRange(response.Schedules.Count, 5, 12);
        // Список начинается слотом раньше настоящего, дальше окна идут без промежутков.
        Assert.True(response.Schedules[0].EndTime.ToDateTimeOffset() <= now);
        Assert.True(Covers(response.Schedules[1], now));
        for (var i = 1; i < response.Schedules.Count; i++)
        {
            Assert.Equal(response.Schedules[i - 1].EndTime, response.Schedules[i].StartTime);
        }

        Assert.All(response.Schedules, schedule => Assert.Matches($"^tenants/{Segment}/targets/{Segment}/vsSchedules/{Segment}$", schedule.Name));
        Assert.Single(response.Schedules.Select(schedule => schedule.ScheduleSetId).Distinct());
        Assert.StartsWith("runx-", response.Schedules[0].ScheduleSetId);
        foreach (var schedule in response.Schedules)
        {
            AssertTwoKnownStages(schedule.RegularSettings.Stages);
            AssertTwoKnownStages(schedule.XSettings.Stages);
            AssertTwoKnownStages(schedule.LeagueSettings.Stages);
            Assert.Equal(2, schedule.BankaraSettings.Count);
            Assert.All(schedule.BankaraSettings, bankara => AssertTwoKnownStages(bankara.Stages));
            var rules = new[] { schedule.BankaraSettings[0].Rule, schedule.BankaraSettings[1].Rule, schedule.XSettings.Rule, schedule.LeagueSettings.Rule };
            Assert.Equal(4, rules.Distinct().Count());
            Assert.All(rules, rule => Assert.InRange(rule, 1, 4));
        }

        Assert.Equal(16, response.Etag.Length);
    }

    [Fact]
    public async Task SelectVsSchedules_SameMoment_GivesSameEtag_AndNextSlotMovesTheList()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var client = new ScheduleApi.ScheduleClient(host.Server.CreateChannel());
        var at = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 7200 * 7200 + 1800);
        var first = await client.SelectVsSchedulesAsync(Request(at), NplnTestServer.TenantMetadata());
        var again = await client.SelectVsSchedulesAsync(Request(at), NplnTestServer.TenantMetadata());
        var later = await client.SelectVsSchedulesAsync(Request(at.AddHours(2)), NplnTestServer.TenantMetadata());

        Assert.Equal(first.Etag, again.Etag);
        Assert.Equal(first.Schedules.Select(schedule => schedule.Name), again.Schedules.Select(schedule => schedule.Name));
        Assert.Equal(first.Schedules[1].Name, later.Schedules[0].Name);

        SelectVsSchedulesRequest Request(DateTimeOffset moment) => new() { Target = Target, CurrentTime = Timestamp.FromDateTimeOffset(moment) };
    }

    [Fact]
    public async Task SelectVsSchedules_WithoutCurrentTime_UsesServerClock()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var response = await new ScheduleApi.ScheduleClient(host.Server.CreateChannel())
            .SelectVsSchedulesAsync(new SelectVsSchedulesRequest(), NplnTestServer.TenantMetadata());

        Assert.InRange(response.Schedules.Count, 5, 12);
        Assert.True(Covers(response.Schedules[1], DateTimeOffset.UtcNow));
        Assert.Matches($"^tenants/{NplnTestServer.TenantId}/targets/default/vsSchedules/{Segment}$", response.Schedules[0].Name);
    }

    [Fact]
    public async Task SelectVsParams_StandsOnRotationTimeBase()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var at = DateTimeOffset.UtcNow;
        var client = new ScheduleApi.ScheduleClient(host.Server.CreateChannel());
        var slots = await client.SelectVsSchedulesAsync(new SelectVsSchedulesRequest { Target = Target, CurrentTime = Timestamp.FromDateTimeOffset(at) }, NplnTestServer.TenantMetadata());
        var response = await client.SelectVsParamsAsync(new SelectVsParamsRequest { Target = Target, CurrentTime = Timestamp.FromDateTimeOffset(at) }, NplnTestServer.TenantMetadata());

        Assert.Matches($"^tenants/{Segment}/targets/{Segment}/vsParams/{Segment}$", response.Params.Name);
        Assert.Equal(slots.Schedules[1].StartTime, response.Params.Timestamp1);
        Assert.Equal(slots.Schedules[1].StartTime, response.Params.Timestamp2);
        Assert.Equal(slots.Schedules[0].ScheduleSetId, response.Params.ParamsSetId);
        // Игра читает только словарь атрибутов, и все его ключи необязательны: словарь пуст.
        Assert.True(response.Params.Attributes is null || response.Params.Attributes.Fields.Count == 0);
    }

    [Fact]
    public async Task SelectCoopSchedules_HasCurrentAndNextTwoShifts()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var now = DateTimeOffset.UtcNow;
        var response = await new ScheduleApi.ScheduleClient(host.Server.CreateChannel()).SelectCoopSchedulesAsync(
            new SelectCoopSchedulesRequest { Target = Target, CurrentTime = Timestamp.FromDateTimeOffset(now) },
            NplnTestServer.TenantMetadata());

        // Игре нужны смена, покрывающая настоящее, и две следующие.
        Assert.InRange(response.Schedules.Count, 3, 10);
        Assert.True(Covers(response.Schedules[0], now));
        for (var i = 1; i < response.Schedules.Count; i++)
        {
            Assert.Equal(response.Schedules[i - 1].EndTime, response.Schedules[i].StartTime);
        }

        var setIds = response.Schedules.Select(schedule => schedule.ScheduleSetId).Distinct().ToList();
        Assert.Single(setIds);
        foreach (var schedule in response.Schedules)
        {
            Assert.Matches($"^tenants/{Segment}/targets/{Segment}/coopSchedules/{Segment}$", schedule.Name);
            Assert.Equal(schedule.StartTime.ToDateTimeOffset().ToString("yyyyMMddHHmmss"), schedule.ShiftId);
            Assert.Equal(schedule.StartTime, schedule.Timestamp);
            var normal = schedule.Normal;
            Assert.NotNull(normal);
            Assert.Contains(normal.Stage, KnownCoopStages);
            Assert.Equal(new[] { -1L, -1L, -1L, -1L }, normal.MainWeapons);
            Assert.Equal(-1, normal.KumaWeapon);
            Assert.True(IsKnownGear(normal.RewardType, normal.RewardGearId), $"{normal.RewardType} {normal.RewardGearId}");
        }

        Assert.Equal(16, response.Etag.Length);
    }

    [Fact]
    public async Task SelectSeasonSchedules_ReturnsSingleSeasonCoveringNow()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var now = DateTimeOffset.UtcNow;
        var client = new ScheduleApi.ScheduleClient(host.Server.CreateChannel());
        var vs = await client.SelectVsSchedulesAsync(new SelectVsSchedulesRequest { CurrentTime = Timestamp.FromDateTimeOffset(now) }, NplnTestServer.TenantMetadata());
        var response = await client.SelectSeasonSchedulesAsync(
            new SelectSeasonSchedulesRequest { Tenant = NplnNames.CurrentTenant, Target = "default", CurrentTime = Timestamp.FromDateTimeOffset(now) },
            NplnTestServer.TenantMetadata());

        // Игра смотрит на последнюю запись: она обязана покрывать настоящий момент, пустой список не проходит.
        var season = Assert.Single(response.Schedules);
        Assert.Matches($"^tenants/{Segment}/seasonSchedules/{Segment}$", season.Name);
        Assert.True(Covers(season, now));
        Assert.InRange(season.Field2, 0, 9);
        Assert.Equal(vs.Schedules[0].ScheduleSetId, season.ScheduleSetId);
    }

    [Fact]
    public async Task SelectLeagueSchedules_WithoutEvents_IsEmptyAndAccepted()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var response = await new ScheduleApi.ScheduleClient(host.Server.CreateChannel()).SelectLeagueSchedulesAsync(
            new SelectLeagueSchedulesRequest { Target = Target, CurrentTime = Timestamp.FromDateTimeOffset(DateTimeOffset.UtcNow) },
            NplnTestServer.TenantMetadata());

        Assert.Empty(response.Schedules);
    }

    [Fact]
    public async Task Schedule_WithoutTenantMetadata_IsUnimplemented()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            new ScheduleApi.ScheduleClient(host.Server.CreateChannel()).SelectVsSchedulesAsync(new SelectVsSchedulesRequest(), new Metadata()).ResponseAsync);

        Assert.Equal(StatusCode.Unimplemented, exception.StatusCode);
    }

    private static bool Covers(VsSchedule schedule, DateTimeOffset at) => Covers(schedule.StartTime, schedule.EndTime, at);

    private static bool Covers(CoopSchedule schedule, DateTimeOffset at) => Covers(schedule.StartTime, schedule.EndTime, at);

    private static bool Covers(SeasonSchedule schedule, DateTimeOffset at) => Covers(schedule.StartTime, schedule.EndTime, at);

    private static bool Covers(Timestamp start, Timestamp end, DateTimeOffset at) =>
        start.ToDateTimeOffset() <= at && at < end.ToDateTimeOffset();

    private static void AssertTwoKnownStages(Google.Protobuf.Collections.RepeatedField<int> stages)
    {
        Assert.Equal(2, stages.Count);
        Assert.Equal(2, stages.Distinct().Count());
        Assert.All(stages, stage => Assert.InRange(stage, 1, 26));
    }

    private static bool IsKnownGear(string type, int gearId) => type switch
    {
        "Head" => KnownHeadGear.Contains(gearId),
        "Clothes" => KnownClothesGear.Contains(gearId),
        "Shoes" => KnownShoesGear.Contains(gearId),
        _ => false,
    };
}
