using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Nn.Npln.Errdetails;
using Nn.Npln.Toyohr.V1;
using RunX.Npln.Domain;

namespace RunX.NplnTests.Schedule;

/// <summary>Служба фестиваля между фестивалями: холл открывается, а отсутствующие ресурсы отвечают «не найдено» после заголовков.</summary>
public sealed class SplatfestServiceTests
{
    private const string IdleFest = "JUEA-00000";

    [Fact]
    public async Task SelectFestSchedule_ForAnyRegion_IsFutureIdleScheduleThatKeepsLobbyScreen()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var before = DateTimeOffset.UtcNow;
        using var call = new FestService.FestServiceClient(host.Server.CreateChannel()).SelectFestScheduleAsync(
            new SelectFestScheduleRequest { Tenant = NplnNames.CurrentTenant, Region = "JP", Target = "tenants/current/targets/default" },
            NplnTestServer.TenantMetadata());

        Assert.Equal("Unary", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var schedule = (await call).Schedule;
        var after = DateTimeOffset.UtcNow;
        var tenant = NplnTestServer.TenantResource;

        Assert.Equal(tenant + "/festSchedules/" + IdleFest, schedule.Name);
        Assert.Equal(tenant + "/fests/" + IdleFest, schedule.Fest);
        Assert.Equal("default", schedule.Target);
        Assert.Equal(new[] { "JP", "US", "EU", "AP" }, schedule.FestRegions);
        // Набора данных фестиваля нет: расписание не должно заставлять игру читать его.
        Assert.Equal(string.Empty, schedule.FestGameData);
        Assert.Equal(string.Empty, schedule.FestGameDataRevision);

        // Сейчас раньше открытия: isFestOpened() ложен, и игра не запрашивает ключ, результат и запись.
        // Все пять моментов строго возрастают.
        var open = schedule.Timetable.OpenTime.ToDateTimeOffset();
        var start = schedule.Timetable.StartTime.ToDateTimeOffset();
        var mid = schedule.Timetable.MidTime.ToDateTimeOffset();
        var end = schedule.Timetable.EndTime.ToDateTimeOffset();
        var close = schedule.Timetable.CloseTime.ToDateTimeOffset();
        Assert.True(before < open, "открытие должно быть в будущем");
        Assert.True(open < start && start < mid && mid < end && end < close);
        // Открытие приходится на год позже сегодняшней даты.
        var earliest = new DateTimeOffset(before.UtcDateTime.Date, TimeSpan.Zero).AddYears(1);
        Assert.True(open == earliest || open == earliest.AddDays(1), $"{open} не на год позже сегодняшнего дня");

        Assert.Equal(4, schedule.FestPublishments.Count);
        Assert.All(schedule.FestPublishments.Values, publishment =>
        {
            Assert.Equal(open, publishment.StartTime.ToDateTimeOffset());
            Assert.Equal(close, publishment.EndTime.ToDateTimeOffset());
        });
    }

    [Fact]
    public async Task CreateFestEntry_WhenNoFestRuns_IsFailedPrecondition()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var (accessToken, userName) = await host.Server.SignInAsync();
        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            new FestService.FestServiceClient(host.Server.CreateChannel()).CreateFestEntryAsync(
                new CreateFestEntryRequest
                {
                    Parent = NplnTestServer.TenantResource + "/fests/" + IdleFest,
                    FestEntry = new FestEntry { FestTeam = "alpha", FestRegion = "JP" },
                },
                NplnTestServer.CallerMetadata(accessToken, userName)).ResponseAsync);

        Assert.Equal(StatusCode.FailedPrecondition, exception.StatusCode);
        Assert.Equal(NError.DetailCodeTypeOneofCase.FailedPreconditionDetailCode, NplnTestServer.ErrorDetail(exception)?.DetailCodeTypeCase);
        Assert.Equal("no Splatfest is running", exception.Status.Detail);
    }

    [Fact]
    public async Task GetFestEntry_WhenAbsent_IsNotFoundAfterHeadersWithNintendoShape()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var (accessToken, userName) = await host.Server.SignInAsync();
        var name = NplnTestServer.TenantResource + "/fests/" + IdleFest + "/entries/" + userName;
        using var call = new FestService.FestServiceClient(host.Server.CreateChannel()).GetFestEntryAsync(
            new GetFestEntryRequest { Name = name },
            NplnTestServer.CallerMetadata(accessToken, userName));

        // Игра ждёт заголовки раньше статуса «не найдено», иначе она не продолжает работу.
        var headers = await call.ResponseHeadersAsync;
        Assert.Equal("Unary", headers.GetValue("npln-grpc-type"));
        var exception = await Assert.ThrowsAsync<RpcException>(async () => await call);

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        var detail = NplnTestServer.ErrorDetail(exception);
        Assert.NotNull(detail);
        Assert.Equal(NError.DetailCodeTypeOneofCase.NotFoundDetailCode, detail.DetailCodeTypeCase);
        Assert.Equal(NError.Types.NotFoundDetailCode.NotFoundGeneric, detail.NotFoundDetailCode);
        Assert.Matches("^[0-9a-f]{32}$", detail.TraceId);
        Assert.Equal("NotFound. reason: \"FestEntry:\"" + name + "\" Not Found", exception.Status.Detail);
    }

    [Theory]
    [InlineData("entry", "FestEntry", "/fests/JUEA-00000/entries/u-abc")]
    [InlineData("result", "FestResult", "/festResults/JUEA-00000")]
    [InlineData("key", "FestDecryptionKey", "/fests/JUEA-00000/decryptionKey")]
    public async Task FestResources_WhenAbsent_AreNotFoundAndCarryNoKeyMaterial(string kind, string resource, string suffix)
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var name = NplnTestServer.TenantResource + suffix;
        var client = new FestService.FestServiceClient(host.Server.CreateChannel());
        var metadata = NplnTestServer.TenantMetadata();
        Task pending = kind switch
        {
            "entry" => client.GetFestEntryAsync(new GetFestEntryRequest { Name = name }, metadata).ResponseAsync,
            "result" => client.GetFestResultAsync(new GetFestResultRequest { Name = name }, metadata).ResponseAsync,
            _ => client.GetFestDecryptionKeyAsync(new GetFestDecryptionKeyRequest { Name = name, ShowAllKeys = true }, metadata).ResponseAsync,
        };

        var exception = await Assert.ThrowsAsync<RpcException>(() => pending);

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        Assert.Equal(NError.Types.NotFoundDetailCode.NotFoundGeneric, NplnTestServer.ErrorDetail(exception)?.NotFoundDetailCode);
        Assert.Equal("NotFound. reason: \"" + resource + ":\"" + name + "\" Not Found", exception.Status.Detail);
    }

    [Fact]
    public async Task SelectFestBreakingNews_WithoutToken_IsUnauthenticated_AndWithToken_IsEmpty()
    {
        await using var host = await ScheduleTestHost.StartAsync();
        var client = new FestService.FestServiceClient(host.Server.CreateChannel());
        var request = new SelectFestBreakingNewsRequest { Parent = NplnTestServer.TenantResource + "/fests/" + IdleFest, Region = "JP" };

        var exception = await Assert.ThrowsAsync<RpcException>(() => client.SelectFestBreakingNewsAsync(request, NplnTestServer.TenantMetadata()).ResponseAsync);
        Assert.Equal(StatusCode.Unauthenticated, exception.StatusCode);
        Assert.Equal(NError.Types.UnauthenticatedDetailCode.UnauthenticatedTokenInvalid, NplnTestServer.ErrorDetail(exception)?.UnauthenticatedDetailCode);

        var (accessToken, userName) = await host.Server.SignInAsync();
        var response = await client.SelectFestBreakingNewsAsync(request, NplnTestServer.CallerMetadata(accessToken, userName));
        Assert.Empty(response.BreakingNews);
    }
}
