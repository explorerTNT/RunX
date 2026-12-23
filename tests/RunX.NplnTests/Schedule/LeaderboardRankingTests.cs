using RunX.Npln.Domain;

namespace RunX.NplnTests.Schedule;

/// <summary>Места, страницы и квантили таблицы лидеров.</summary>
public sealed class LeaderboardRankingTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 23, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Order_PutsHigherScoreFirst_ThenEarlierRecord_ThenName()
    {
        LeaderboardEntry[] entries =
        [
            new("late", 100, At, At.AddMinutes(5)),
            new("zed", 100, At, At),
            new("low", 50, At, At),
            new("amy", 100, At, At),
            new("top", 300, At, At.AddHours(1)),
        ];
        var ordered = entries.OrderBy(entry => entry, LeaderboardOrder.Instance).Select(entry => entry.UserName);
        Assert.Equal(new[] { "top", "amy", "zed", "late", "low" }, ordered);
    }

    [Fact]
    public void Rank_TiedScoresShareTiedRank_WhileListRankStaysSequential()
    {
        var ranked = LeaderboardRanking.Rank(Many(4));
        Assert.Equal(new[] { (1, 1), (2, 2), (3, 3), (4, 4) }, ranked.Select(row => (row.Rank, row.TiedRank)));
        var tied = LeaderboardRanking.Rank(new[] { Entry("a", 120), Entry("b", 100), Entry("c", 100), Entry("d", 80) });
        Assert.Equal(new[] { (1, 1), (2, 2), (3, 2), (4, 4) }, tied.Select(row => (row.Rank, row.TiedRank)));
    }

    [Fact]
    public void Page_TopWithLimitAndOffset_ReturnsThatSliceAndCapsAtHundred()
    {
        var ordered = Many(250);
        Assert.Equal((0, 100), LeaderboardRanking.Page(ordered, 0, 0, null));
        Assert.Equal((10, 20), LeaderboardRanking.Page(ordered, 20, 10, null));
        Assert.Equal((999, 0), LeaderboardRanking.Page(ordered, 10, 999, null));
    }

    [Fact]
    public void Page_AroundPlayer_CentresTheWindowOnHim()
    {
        var ordered = Many(250);
        Assert.Equal((195, 50), LeaderboardRanking.Page(ordered, 50, null, "p220"));
        Assert.Equal((0, 50), LeaderboardRanking.Page(ordered, 50, null, "p005"));
        Assert.Equal((-1, 0), LeaderboardRanking.Page(ordered, 50, null, "nobody"));
    }

    [Fact]
    public void ScoreAtQuantile_TopFraction_IsBoundaryOfBestResults()
    {
        var ordered = Many(100);
        Assert.Equal(96, LeaderboardRanking.ScoreAtQuantile(ordered, 0.05));
        Assert.Equal(51, LeaderboardRanking.ScoreAtQuantile(ordered, 0.5));
        Assert.Equal(51, LeaderboardRanking.ScoreAtQuantile(ordered, 50));
        Assert.Equal(100, LeaderboardRanking.ScoreAtQuantile(ordered, 0));
        Assert.Equal(100, LeaderboardRanking.ScoreAtQuantile(ordered, -3));
        Assert.Equal(100, LeaderboardRanking.ScoreAtQuantile(ordered, double.NaN));
        Assert.Equal(1, LeaderboardRanking.ScoreAtQuantile(ordered, 1));
        Assert.Equal(1, LeaderboardRanking.ScoreAtQuantile(ordered, 150));
        Assert.Equal(0, LeaderboardRanking.ScoreAtQuantile(Array.Empty<LeaderboardEntry>(), 0.5));
    }

    /// <summary>n строк: лучший результат n, дальше по убыванию, каждый следующий достигнут позже.</summary>
    private static LeaderboardEntry[] Many(int count) =>
        Enumerable.Range(0, count).Select(i => new LeaderboardEntry("p" + i.ToString("D3"), count - i, At, At.AddMinutes(i))).ToArray();

    private static LeaderboardEntry Entry(string name, long score) => new(name, score, At, At);
}
