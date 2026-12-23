using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Nn.Npln.Errdetails;
using Nn.Npln.Leaderboard.V1;
using RunX.Npln.Domain;

namespace RunX.NplnTests.Schedule;

/// <summary>Таблицы лидеров глазами игры: места, страницы вокруг игрока и квантили из итогов матчей.</summary>
public sealed class LeaderboardQueryServiceTests
{
    private const string Shift = "20261220160000";

    private const string Chart = "categories/BigRun/seasons/" + Shift;

    [Fact]
    public async Task Leaderboard_WithoutToken_IsUnauthenticated()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var client = new LeaderboardService.LeaderboardServiceClient(host.Server.CreateChannel());
        var metadata = NplnTestServer.TenantMetadata();

        var browse = await Assert.ThrowsAsync<RpcException>(() => client.BrowseLeaderboardAsync(new BrowseLeaderboardRequest { Name = Chart }, metadata).ResponseAsync);
        var quantiles = await Assert.ThrowsAsync<RpcException>(() => client.RetrieveQuantileScoresAsync(new RetrieveQuantileScoresRequest { Name = Chart }, metadata).ResponseAsync);

        Assert.Equal(StatusCode.Unauthenticated, browse.StatusCode);
        Assert.Equal(StatusCode.Unauthenticated, quantiles.StatusCode);
        Assert.Equal(NError.Types.UnauthenticatedDetailCode.UnauthenticatedTokenInvalid, NplnTestServer.ErrorDetail(browse)?.UnauthenticatedDetailCode);
    }

    [Fact]
    public async Task Leaderboard_ForUnknownChart_IsEmpty()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var (accessToken, userName) = await host.Server.SignInAsync();
        var client = new LeaderboardService.LeaderboardServiceClient(host.Server.CreateChannel());
        var metadata = NplnTestServer.CallerMetadata(accessToken, userName);

        Assert.Empty((await client.BrowseLeaderboardAsync(new BrowseLeaderboardRequest { Name = "tenants/current/categories/BigRun/seasons/20260101000000" }, metadata)).RankScores);
        Assert.Empty((await client.BrowseLeaderboardAsync(new BrowseLeaderboardRequest(), metadata)).RankScores);
        Assert.Empty((await client.RetrieveQuantileScoresAsync(new RetrieveQuantileScoresRequest { Name = Chart }, metadata)).QuantileScores);
    }

    [Fact]
    public async Task BrowseLeaderboard_AfterVerdicts_RanksBestScoreOfEachPlayer()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var (accessToken, userName) = await host.Server.SignInAsync();
        await RecordRankingAsync(host);
        var client = new LeaderboardService.LeaderboardServiceClient(host.Server.CreateChannel());
        var tenant = NplnTestServer.TenantResource;

        var response = await client.BrowseLeaderboardAsync(new BrowseLeaderboardRequest { Name = NplnNames.CurrentTenant + "/" + Chart }, NplnTestServer.CallerMetadata(accessToken, userName));

        Assert.Equal(new[] { "u-alpha", "u-bravo", "u-charlie", "u-delta", "u-echo" }, response.RankScores.Select(row => NplnNames.LastSegment(row.Holders[0].User)));
        Assert.Equal(new[] { 120L, 100L, 100L, 100L, 80L }, response.RankScores.Select(row => row.Score));
        Assert.Equal(new[] { 1L, 2L, 3L, 4L, 5L }, response.RankScores.Select(row => row.Rank));
        // Равные результаты делят место: 100 икринок у троих.
        Assert.Equal(new[] { 1L, 2L, 2L, 2L, 5L }, response.RankScores.Select(row => row.TiedRank));
        Assert.All(response.RankScores, row => Assert.Equal(5, row.TotalCount));

        var best = response.RankScores[0];
        Assert.Equal(tenant + "/" + Chart + "/scores/u-alpha", best.Name);
        Assert.Equal(tenant + "/holders/u-alpha", best.Holders[0].Name);
        Assert.Equal(tenant + "/users/u-alpha", best.Holders[0].User);
        Assert.True(best.Holders[0].ShortId > 0);
        Assert.Equal(tenant + "/" + Chart, best.Chart);
        Assert.Equal(best.UpdateTime.ToDateTimeOffset(), best.RecordTime.ToDateTimeOffset());
    }

    [Fact]
    public async Task BrowseLeaderboard_TopPage_ReturnsSliceWithTotalCount()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var (accessToken, userName) = await host.Server.SignInAsync();
        await RecordRankingAsync(host);
        var client = new LeaderboardService.LeaderboardServiceClient(host.Server.CreateChannel());
        var metadata = NplnTestServer.CallerMetadata(accessToken, userName);
        var request = new BrowseLeaderboardRequest { Name = Chart, Top = new BrowseCondition { Limit = 2, Offset = 1 } };

        var response = await client.BrowseLeaderboardAsync(request, metadata);

        Assert.Equal(new[] { "u-bravo", "u-charlie" }, response.RankScores.Select(row => NplnNames.LastSegment(row.Holders[0].User)));
        Assert.Equal(new[] { 2L, 3L }, response.RankScores.Select(row => row.Rank));
        Assert.All(response.RankScores, row => Assert.Equal(5, row.TotalCount));
    }

    [Fact]
    public async Task BrowseLeaderboard_AroundPlayer_CentresOnHim_AndAroundUnknownIsEmpty()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var (accessToken, userName) = await host.Server.SignInAsync();
        await RecordRankingAsync(host);
        var client = new LeaderboardService.LeaderboardServiceClient(host.Server.CreateChannel());
        var metadata = NplnTestServer.CallerMetadata(accessToken, userName);
        var tenant = NplnTestServer.TenantResource;

        var around = await client.BrowseLeaderboardAsync(new BrowseLeaderboardRequest { Name = Chart, Around = new BrowseCondition { Holder = tenant + "/holders/u-echo", Limit = 2 } }, metadata);
        var unknown = await client.BrowseLeaderboardAsync(new BrowseLeaderboardRequest { Name = Chart, Around = new BrowseCondition { Holder = tenant + "/holders/u-nobody" } }, metadata);

        Assert.Equal(new[] { "u-delta", "u-echo" }, around.RankScores.Select(row => NplnNames.LastSegment(row.Holders[0].User)));
        Assert.Empty(unknown.RankScores);
    }

    [Fact]
    public async Task RetrieveQuantileScores_ReturnsBoundaryScoresOfChart()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var (accessToken, userName) = await host.Server.SignInAsync();
        await RecordRankingAsync(host);
        var client = new LeaderboardService.LeaderboardServiceClient(host.Server.CreateChannel());
        var request = new RetrieveQuantileScoresRequest
        {
            Name = Chart,
            Quantiles =
            {
                new QuantileScore { Quantile = 0 },
                new QuantileScore { Name = "half", Quantile = 0.5 },
                new QuantileScore { Quantile = 1 },
                new QuantileScore { Quantile = 100 },
            },
        };

        var response = await client.RetrieveQuantileScoresAsync(request, NplnTestServer.CallerMetadata(accessToken, userName));

        Assert.Equal(new[] { 120L, 100L, 80L, 80L }, response.QuantileScores.Select(quantile => quantile.Score));
        Assert.Equal(new[] { 0, 0.5, 1, 100 }, response.QuantileScores.Select(quantile => quantile.Quantile));
        Assert.Equal(
            new[] { NplnTestServer.TenantResource + "/" + Chart + "/quantiles/0", "half", NplnTestServer.TenantResource + "/" + Chart + "/quantiles/2", NplnTestServer.TenantResource + "/" + Chart + "/quantiles/3" },
            response.QuantileScores.Select(quantile => quantile.Name));
        Assert.All(response.QuantileScores, quantile => Assert.NotNull(quantile.UpdateTime));
    }

    /// <summary>Лучшие результаты: alpha 120, bravo/charlie/delta по 100, echo 80; слабейшие итоги не считаются.</summary>
    private static async Task RecordRankingAsync(ScheduleTestHost host)
    {
        await host.RecordAsync("rank-1", VerdictDocuments.Coop("BigRun", Shift, 100, "u-alpha", "u-bravo", "u-charlie"));
        await host.RecordAsync("rank-2", VerdictDocuments.Coop("BigRun", Shift, 120, "u-alpha"));
        await host.RecordAsync("rank-3", VerdictDocuments.Coop("BigRun", Shift, 100, "u-delta"));
        await host.RecordAsync("rank-4", VerdictDocuments.Coop("BigRun", Shift, 80, "u-echo"));
        await host.RecordAsync("rank-5", VerdictDocuments.Coop("BigRun", Shift, 90, "u-alpha"));
    }
}
