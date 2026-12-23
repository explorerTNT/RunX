using Grpc.Core;
using Nn.Npln.Maintenance.V1;

namespace RunX.Npln.Adapters;

/// <summary>
/// Служба nn.npln.maintenance.v1.MaintenanceScheduleService. Технического обслуживания нет и не планируется,
/// поэтому подписка держится сигналами удержания и ничего не сообщает. Сама она не закрывается.
/// </summary>
public sealed class MaintenanceScheduleService(SocialOptions options, SocialStreamLifetime lifetime, TimeProvider clock) : Nn.Npln.Maintenance.V1.MaintenanceScheduleService.MaintenanceScheduleServiceBase
{
    /// <inheritdoc />
    public override Task SubscribeMaintenanceSchedules(SubscribeMaintenanceSchedulesRequest request, IServerStreamWriter<SubscribeMaintenanceSchedulesResponse> responseStream, ServerCallContext context) =>
        SocialStreams.HoldAsync(
            async token =>
            {
                _ = NplnCalls.From(context);
                var keepAlive = new SubscribeMaintenanceSchedulesResponse { KeepAlive = new Nn.Npln.Maintenance.V1.KeepAlive() };
                while (true)
                {
                    await responseStream.WriteAsync(keepAlive, token).ConfigureAwait(false);
                    await Task.Delay(options.MaintenanceHeartbeat, clock, token).ConfigureAwait(false);
                }
            },
            lifetime,
            context);
}
