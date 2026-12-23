using System.Diagnostics;
using Grpc.Core;
using Nn.Npln.Friends.V1;
using Nn.Npln.Maintenance.V1;
using Nn.Npln.Messaging.V1;
using Nn.Npln.Toyohr.V1;

namespace RunX.NplnTests.Social;

/// <summary>
/// Остановка хоста завершает каждый открытый поток социальных служб ответом Cancelled и не ждёт таймаута остановки.
/// Клиент ведёт себя как консоль: на каждом потоке всегда есть незавершённое чтение.
/// </summary>
public sealed class SocialStreamLifetimeTests
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task StoppingTheHost_EndsEveryOpenStreamWithCancelled()
    {
        var context = await SocialTestServer.StartAsync(options =>
        {
            options.PresenceBeat = TimeSpan.FromMinutes(1);
            options.FriendBeat = TimeSpan.FromMinutes(1);
            options.LobbyHeartbeat = TimeSpan.FromMinutes(1);
            options.MessageBeat = TimeSpan.FromMinutes(1);
            options.MaintenanceHeartbeat = TimeSpan.FromMinutes(1);
        });
        var me = await context.SignInFirstAsync();
        using var channel = context.CreateChannel();
        var presence = new Nn.Npln.Friends.V1.PresenceService.PresenceServiceClient(channel);
        var friends = new Nn.Npln.Friends.V1.Friends.FriendsClient(channel);
        var lobby = new Nn.Npln.Toyohr.V1.LobbyMessaging.LobbyMessagingClient(channel);
        var messaging = new Nn.Npln.Messaging.V1.Messaging.MessagingClient(channel);
        var maintenance = new Nn.Npln.Maintenance.V1.MaintenanceScheduleService.MaintenanceScheduleServiceClient(channel);

        using var keepAlive = presence.KeepAlive(me.Metadata);
        using var presences = presence.SubscribePresences(new SubscribePresencesRequest(), me.Metadata);
        using var friendUsers = friends.SubscribeFriendUsers(new SubscribeFriendUsersRequest(), me.Metadata);
        using var lobbyMessages = lobby.RecvMessage(new Nn.Npln.Toyohr.V1.RecvMessageRequest(), me.Metadata);
        using var directMessages = messaging.RecvMessage(new Nn.Npln.Messaging.V1.RecvMessageRequest { User = "tenants/current/users/current" }, me.Metadata);
        using var schedules = maintenance.SubscribeMaintenanceSchedules(new SubscribeMaintenanceSchedulesRequest(), NplnTestServer.TenantMetadata());
        // Поток присутствия у игрока без друзей открывается двумя сообщениями: сигнал и окончание перечисления.
        var streams = new (Func<TimeSpan, Task> Read, int Opening)[]
        {
            (Reader(keepAlive.ResponseStream), 1),
            (Reader(presences.ResponseStream), 2),
            (Reader(friendUsers.ResponseStream), 1),
            (Reader(lobbyMessages.ResponseStream), 1),
            (Reader(directMessages.ResponseStream), 1),
            (Reader(schedules.ResponseStream), 1),
        };
        foreach (var (read, opening) in streams)
        {
            for (var index = 0; index < opening; index++)
            {
                await read(Soon);
            }
        }

        var ends = streams.Select(stream => stream.Read(TimeSpan.FromSeconds(25))).ToArray();
        var stopping = Stopwatch.StartNew();
        await context.Server.DisposeAsync();
        Assert.True(stopping.Elapsed < TimeSpan.FromSeconds(20), "остановка хоста ждала открытые потоки весь таймаут");

        foreach (var end in ends)
        {
            var exception = await Assert.ThrowsAsync<RpcException>(() => end);
            Assert.Equal(StatusCode.Cancelled, exception.StatusCode);
        }
    }

    private static Func<TimeSpan, Task> Reader<T>(IAsyncStreamReader<T> stream) where T : class
    {
        var reader = new SocialStreamReader<T>(stream);
        return async timeout => await reader.NextAsync(timeout);
    }
}
