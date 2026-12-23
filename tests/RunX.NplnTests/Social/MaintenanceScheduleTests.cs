using Grpc.Core;
using Nn.Npln.Maintenance.V1;
using MaintenanceClient = Nn.Npln.Maintenance.V1.MaintenanceScheduleService.MaintenanceScheduleServiceClient;
using RunX.Npln.Domain;

namespace RunX.NplnTests.Social;

/// <summary>Подписка на расписание обслуживания: обслуживания нет, поток держится сигналами удержания.</summary>
public sealed class MaintenanceScheduleTests
{
    [Fact]
    public async Task SubscribeMaintenanceSchedules_KeepAlivesAndNeverCloses()
    {
        var context = await SocialTestServer.StartAsync(options => options.MaintenanceHeartbeat = TimeSpan.FromMilliseconds(150));
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        using var channel = context.CreateChannel();
        using var call = new MaintenanceClient(channel).SubscribeMaintenanceSchedules(new SubscribeMaintenanceSchedulesRequest { Tenant = NplnNames.CurrentTenant }, me.Metadata);

        Assert.Equal("ServerStreaming", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var reader = new SocialStreamReader<SubscribeMaintenanceSchedulesResponse>(call.ResponseStream);

        var opening = await reader.NextAsync(TimeSpan.FromSeconds(5));
        // Пустой сигнал удержания: поле keep_alive без полей, 2 байта на проводе.
        Assert.Equal(SubscribeMaintenanceSchedulesResponse.ResponseOneofCase.KeepAlive, opening.ResponseCase);
        Assert.Equal("1200", SocialTestMessages.Hex(opening));

        var beats = await reader.CollectAsync(TimeSpan.FromSeconds(2));
        Assert.NotEmpty(beats);
        Assert.All(beats, beat => Assert.Equal("1200", SocialTestMessages.Hex(beat)));
    }
}
