using Microsoft.Extensions.Logging.Abstractions;
using Nn.Npln.Common;
using RunX.Npln.Adapters;
using RunX.Npln.Domain;

namespace RunX.NplnTests.Schedule;

/// <summary>Порт приёма итогов: чтение решения судьи и попадание его в таблицы и счётчики.</summary>
public sealed class VerdictRecorderTests
{
    private const string Shift = "20261220160000";

    [Fact]
    public async Task Read_CollectsPlayersFromUsersTeamsAndPlayerInfo_AndReadsScores()
    {
        var document = new MapValue
        {
            Fields =
            {
                ["golden_ikura_num"] = new Value { IntegerValue = 77 },
                ["coop_mode"] = new Value { StringValue = " BigRun " },
                ["shift_id"] = new Value { StringValue = Shift },
                ["league_part_id"] = new Value { StringValue = "tenants/t/targets/x/leagueSchedules/event-1/slots/2" },
                ["est_mmr_team1"] = new Value { IntegerValue = 2100 },
                ["users"] = new Value { ArrayValue = new ArrayValue { Values = { new Value { StringValue = "u-alpha" }, new Value { StringValue = " u-beta " }, new Value { StringValue = "  " } } } },
                ["teams"] = new Value
                {
                    MapValue = new MapValue
                    {
                        Fields =
                        {
                            ["team1"] = new Value { ArrayValue = new ArrayValue { Values = { new Value { StringValue = "u-beta" }, new Value { StringValue = "u-gamma" }, new Value { StringValue = "bad/name" } } } },
                            ["team2"] = new Value { ArrayValue = new ArrayValue() },
                        },
                    },
                },
                ["player_info"] = new Value
                {
                    ArrayValue = new ArrayValue
                    {
                        Values =
                        {
                            new Value { MapValue = new MapValue { Fields = { ["npln_user_id"] = new Value { StringValue = "u-delta" }, ["rank"] = new Value { IntegerValue = 3 } } } },
                            new Value { MapValue = new MapValue { Fields = { ["other"] = new Value { IntegerValue = 1 } } } },
                        },
                    },
                },
            },
        };

        var verdict = VerdictDocumentReader.Read(" request-1 ", document);

        Assert.NotNull(verdict);
        Assert.Equal("request-1", verdict.RequestId);
        Assert.Equal(new[] { "u-alpha", "u-beta", "u-gamma", "u-delta" }, verdict.Players);
        Assert.Equal(77, verdict.GoldenEggs);
        Assert.Equal("BigRun", verdict.CoopMode);
        Assert.Equal(Shift, verdict.ShiftId);
        Assert.Equal(2100, verdict.TeamScore);
        Assert.Equal("tenants/t/targets/x/leagueSchedules/event-1/slots/2", verdict.LeaguePartId);

        // Служба сессий передаёт поля вердикта словарём, без оболочки документа.
        var fromFields = VerdictDocumentReader.Read("request-1", document.Fields)!;
        Assert.Equal(verdict.Players, fromFields.Players);
        Assert.Equal((verdict.GoldenEggs, verdict.CoopMode, verdict.ShiftId, verdict.LeaguePartId, verdict.TeamScore), (fromFields.GoldenEggs, fromFields.CoopMode, fromFields.ShiftId, fromFields.LeaguePartId, fromFields.TeamScore));
    }

    [Fact]
    public void Read_ForMissingDocumentOrRequest_IsNull_AndMissingFieldsAreDefaults()
    {
        Assert.Null(VerdictDocumentReader.Read("request-1", (MapValue?)null));
        Assert.Null(VerdictDocumentReader.Read("  ", new MapValue()));
        var empty = VerdictDocumentReader.Read("request-1", new MapValue());
        Assert.NotNull(empty);
        Assert.Empty(empty.Players);
        Assert.Equal(0, empty.GoldenEggs);
        Assert.Equal(string.Empty, empty.CoopMode);
        Assert.Equal(string.Empty, empty.ShiftId);
    }

    [Fact]
    public async Task RecordAsync_ReplayOfSameVerdict_CountsOnce_AndNullIsIgnored()
    {
        var (recorder, boards, counters) = Recorder();
        var verdict = VerdictDocumentReader.Read("request-1", VerdictDocuments.Coop("BigRun", Shift, 50, "u-alpha", "u-beta"))!;

        await recorder.RecordAsync(null, CancellationToken.None);
        await recorder.RecordAsync(verdict, CancellationToken.None);
        await recorder.RecordAsync(verdict with { RequestId = "request-1", GoldenEggs = 50 }, CancellationToken.None);

        var season = counters.Find("counters/BigRun/seasons/" + Shift);
        Assert.Equal(50, season?.Count);
        Assert.Equal(2, season?.Holders.Count);
        Assert.Equal(new[] { 50L, 50L }, boards.Best("categories/BigRun/seasons/" + Shift).Select(entry => entry.Score));
    }

    [Fact]
    public async Task RecordAsync_KeepsBestScoreOfPlayer()
    {
        var (recorder, boards, _) = Recorder();
        foreach (var (request, eggs) in new[] { ("r1", 50L), ("r2", 80L), ("r3", 60L), ("r4", 80L) })
        {
            await recorder.RecordAsync(VerdictDocumentReader.Read(request, VerdictDocuments.Coop("BigRun", Shift, eggs, "u-alpha"))!, CancellationToken.None);
        }

        var best = Assert.Single(boards.Best("categories/BigRun/seasons/" + Shift));
        Assert.Equal(80, best.Score);
    }

    [Fact]
    public async Task RecordAsync_ForOrdinaryShift_FillsChartButNotBigRunCounter()
    {
        var (recorder, boards, counters) = Recorder();

        await recorder.RecordAsync(VerdictDocumentReader.Read("r1", VerdictDocuments.Coop("TeamContest", Shift, 90, "u-alpha"))!, CancellationToken.None);

        Assert.Equal(90, Assert.Single(boards.Best("categories/TeamContest/seasons/" + Shift)).Score);
        Assert.Null(counters.Find("counters/BigRun/seasons/" + Shift));
    }

    [Fact]
    public async Task RecordAsync_ForLeagueMatch_FillsLeagueChartByEvent()
    {
        var (recorder, boards, counters) = Recorder();

        await recorder.RecordAsync(
            VerdictDocumentReader.Read("r1", VerdictDocuments.League("tenants/t/targets/x/leagueSchedules/event-1/slots/2", 2100, "u-alpha", "u-beta"))!,
            CancellationToken.None);

        Assert.Equal(new[] { 2100L, 2100L }, boards.Best("categories/League/seasons/2").Select(entry => entry.Score));
        Assert.Null(counters.Find("counters/BigRun/seasons/" + Shift));
    }

    [Fact]
    public async Task RecordAsync_ForVerdictWithoutPlayersOrWithForeignNames_ChangesNothing()
    {
        var (recorder, boards, counters) = Recorder();

        await recorder.RecordAsync(VerdictDocumentReader.Read("r1", VerdictDocuments.Coop("BigRun", Shift, 90))!, CancellationToken.None);
        await recorder.RecordAsync(VerdictDocumentReader.Read("r2", VerdictDocuments.Coop("Big Run", Shift, 90, "u-alpha"))!, CancellationToken.None);
        await recorder.RecordAsync(VerdictDocumentReader.Read("r3", VerdictDocuments.Coop("BigRun", "20'26", 90, "u-alpha"))!, CancellationToken.None);

        Assert.Empty(boards.Best("categories/BigRun/seasons/" + Shift));
        Assert.Null(counters.Find("counters/BigRun/seasons/" + Shift));
    }

    private static (InMemoryVerdictRecorder Recorder, InMemoryLeaderboardStore Boards, InMemoryGlobalCounterStore Counters) Recorder()
    {
        var boards = new InMemoryLeaderboardStore();
        var counters = new InMemoryGlobalCounterStore();
        return (new InMemoryVerdictRecorder(boards, counters, TimeProvider.System, NullLogger<InMemoryVerdictRecorder>.Instance), boards, counters);
    }
}
