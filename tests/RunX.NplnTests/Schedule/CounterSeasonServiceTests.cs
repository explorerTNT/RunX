using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Nn.Npln.Errdetails;
using Nn.Npln.Globalcounter.V1;

namespace RunX.NplnTests.Schedule;

/// <summary>Общий счётчик сезона глазами игры: ноль, пока никто не внёс вклад, и сумма после Big Run.</summary>
public sealed class CounterSeasonServiceTests
{
    private const string Shift = "20261220160000";

    private const string Season = "counters/BigRun/seasons/" + Shift;

    [Fact]
    public async Task GetSeason_WithoutToken_IsUnauthenticated()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            new GlobalCounterService.GlobalCounterServiceClient(host.Server.CreateChannel())
                .GetSeasonAsync(new GetSeasonRequest { Name = NplnTestServer.TenantResource + "/" + Season }, NplnTestServer.TenantMetadata()).ResponseAsync);

        Assert.Equal(StatusCode.Unauthenticated, exception.StatusCode);
        Assert.Equal(NError.Types.UnauthenticatedDetailCode.UnauthenticatedTokenInvalid, NplnTestServer.ErrorDetail(exception)?.UnauthenticatedDetailCode);
    }

    [Fact]
    public async Task GetSeason_ForUnknownSeasonWithTenantAlias_IsZeroCounterOpenAroundNow()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var (accessToken, userName) = await host.Server.SignInAsync();
        var before = DateTimeOffset.UtcNow;
        var response = await new GlobalCounterService.GlobalCounterServiceClient(host.Server.CreateChannel()).GetSeasonAsync(
            new GetSeasonRequest { Name = "tenants/current/" + Season },
            NplnTestServer.CallerMetadata(accessToken, userName));
        var after = DateTimeOffset.UtcNow;

        // Псевдоним тенанта заменяется настоящим, чтобы имя ресурса разобралось.
        Assert.Equal(NplnTestServer.TenantResource + "/" + Season, response.Name);
        Assert.Equal(0, response.Count);
        Assert.Equal(0, response.HolderCount);
        Assert.True(response.Field8);
        Assert.False(response.Field9);
        Assert.True(response.StartTime.ToDateTimeOffset() < before);
        Assert.True(response.EndTime.ToDateTimeOffset() > after.AddDays(6));
    }

    [Fact]
    public async Task GetSeason_AfterBigRunVerdict_SumsEggsAndCountsContributors()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var (accessToken, userName) = await host.Server.SignInAsync();
        await host.RecordAsync("request-1", VerdictDocuments.Coop("BigRun", Shift, 120, "u-first", "u-second"));
        // Тот же итог повторно и обычная смена: общий счётчик не растёт.
        await host.RecordAsync("request-1", VerdictDocuments.Coop("BigRun", Shift, 120, "u-first", "u-second"));
        await host.RecordAsync("request-2", VerdictDocuments.Coop("TeamContest", Shift, 90, "u-third"));
        await host.RecordAsync("request-3", VerdictDocuments.Coop("BigRun", Shift, 60, "u-third"));

        var response = await new GlobalCounterService.GlobalCounterServiceClient(host.Server.CreateChannel()).GetSeasonAsync(
            new GetSeasonRequest { Name = NplnTestServer.TenantResource + "/" + Season },
            NplnTestServer.CallerMetadata(accessToken, userName));

        Assert.Equal(180, response.Count);
        Assert.Equal(3, response.HolderCount);
    }

    [Fact]
    public async Task GetSeason_WithEmptyName_IsInvalidArgument()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var (accessToken, userName) = await host.Server.SignInAsync();
        var client = new GlobalCounterService.GlobalCounterServiceClient(host.Server.CreateChannel());
        var metadata = NplnTestServer.CallerMetadata(accessToken, userName);

        foreach (var name in new[] { string.Empty, "   ", "tenants/current/" })
        {
            var exception = await Assert.ThrowsAsync<RpcException>(() => client.GetSeasonAsync(new GetSeasonRequest { Name = name }, metadata).ResponseAsync);
            Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
            Assert.Equal(NError.Types.InvalidArgumentDetailCode.InvalidArgumentGeneric, NplnTestServer.ErrorDetail(exception)?.InvalidArgumentDetailCode);
        }
    }
}
