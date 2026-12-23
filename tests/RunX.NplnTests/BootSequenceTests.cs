using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Google.Protobuf.WellKnownTypes;
using RunX.Npln.Domain;
using ContentModule = RunX.Npln.Adapters.Content.ContentNplnModule;
using ScheduleModule = RunX.Npln.Adapters.ScheduleNplnModule;
using SessionsModule = RunX.Npln.Adapters.Sessions.SessionsNplnModule;
using SocialModule = RunX.Npln.Adapters.SocialNplnModule;
using CloudSaveGrpc = Nn.Npln.Toyohr.V1.CloudSave;
using FriendsGrpc = Nn.Npln.Friends.V1.Friends;
using LockerGrpc = Nn.Npln.Toyohr.V1.Locker;
using LobbyMessagingGrpc = Nn.Npln.Toyohr.V1.LobbyMessaging;
using MaintenanceGrpc = Nn.Npln.Maintenance.V1.MaintenanceScheduleService;
using PresenceGrpc = Nn.Npln.Friends.V1.PresenceService;
using ScheduleGrpc = Nn.Npln.Toyohr.V1.Schedule;
using SessionsGrpc = Nn.Npln.Matchmaking.V1.GameSessionService;
using UserScreeningGrpc = Nn.Npln.Toyohr.V1.UserScreening;

namespace RunX.NplnTests;

/// <summary>
/// Порядок, в котором настоящая консоль входит в холл, одним сценарием через настоящий gRPC-клиент
/// и все службы сервера сразу: вход, серверы задержки, почта лобби, активация друга, присутствие,
/// обслуживание, нарушения, пять выборок расписания, друзья, сохранение, параметры подбора,
/// подписка на присутствие, шкафчик. Каждая служба проверена своими тестами, а здесь важно,
/// чтобы они работали в одной сборке и не расходились в общих вещах: тенанте, игроке, потоках.
/// </summary>
public sealed class BootSequenceTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    [Fact]
    public async Task ConsoleBootOrder_ReachesTheLobby()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Npln:Sessions:StunResponderEnabled"] = "false",
            ["Npln:Sessions:LatencyHost"] = "runx.example",
            ["Npln:Sessions:LatencyPort"] = "3478",
        }).Build();
        await using var server = await NplnTestServer.StartAsync(
            services =>
            {
                ScheduleModule.AddScheduleNpln(services, configuration);
                ContentModule.AddContentNpln(services, configuration);
                SocialModule.AddSocialNpln(services, configuration);
                services.AddSingleton<RunX.Npln.Ports.Sessions.INplnMatchResultSink, RunX.Npln.Adapters.MatchResultVerdicts>();
                SessionsModule.AddSessionsNpln(services, configuration);
            },
            app =>
            {
                ScheduleModule.MapScheduleNpln(app, 0);
                ContentModule.MapContentNpln(app, 0);
                SocialModule.MapSocialNpln(app, 0);
                SessionsModule.MapSessionsNpln(app, 0);
            });
        using var channel = server.CreateChannel();
        var signedIn = await server.SignInAsync();
        var userName = signedIn.UserName;
        var caller = NplnTestServer.CallerMetadata(signedIn.AccessToken, userName);
        var self = NplnTestServer.TenantResource + "/users/" + userName;
        var now = Timestamp.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime);
        using var limit = new CancellationTokenSource(Limit);
        var cancellationToken = limit.Token;

        // Серверы задержки: игра спрашивает их сразу после входа и мерит ответ по UDP.
        var latency = await new SessionsGrpc.GameSessionServiceClient(channel).ListLatencyMeasurementServersAsync(
            new Nn.Npln.Matchmaking.V1.ListLatencyMeasurementServersRequest { Parent = NplnTestServer.TenantResource }, caller);
        Assert.NotEmpty(latency.LatencyMeasurementServers);
        Assert.All(latency.LatencyMeasurementServers, candidate => Assert.Equal("runx.example", candidate.Host));

        // Почта лобби: открывается сигналом удержания, письмо самому себе возвращается обратно.
        var lobby = new LobbyMessagingGrpc.LobbyMessagingClient(channel);
        using (var inbox = lobby.RecvMessage(new Nn.Npln.Toyohr.V1.RecvMessageRequest { User = NplnNames.CurrentTenant + "/users/current" }, caller, null, cancellationToken))
        {
            var opening = Assert.Single(await TakeAsync(inbox.ResponseStream, 1, cancellationToken));
            Assert.Equal(Nn.Npln.Toyohr.V1.RecvMessageResponse.PayloadOneofCase.KeepAlive, opening.PayloadCase);
            await lobby.SendMessageAsync(new Nn.Npln.Toyohr.V1.SendMessageRequest
            {
                User = self,
                ReceiverUsers = { self },
                MessageBody = new Nn.Npln.Toyohr.V1.MessageBody { MessageRequestId = Guid.NewGuid().ToString("N"), MessageType = "NplnLogin" },
            }, caller);
            var echoed = Assert.Single(await TakeAsync(inbox.ResponseStream, 1, cancellationToken));
            Assert.Equal(Nn.Npln.Toyohr.V1.RecvMessageResponse.PayloadOneofCase.Message, echoed.PayloadCase);
            Assert.Equal(self, echoed.Message.SenderUser);
            Assert.Equal("NplnLogin", echoed.Message.MessageBody.MessageType);
        }

        // Активация друга и присутствие: на каждое обновление ровно один сердечный сигнал.
        var friends = new FriendsGrpc.FriendsClient(channel);
        await friends.ActivateUserAsync(new Nn.Npln.Friends.V1.ActivateUserRequest { Name = NplnNames.CurrentTenant + "/users/current" }, caller);
        var presence = new PresenceGrpc.PresenceServiceClient(channel);
        using (var keepAlive = presence.KeepAlive(caller, null, cancellationToken))
        {
            Assert.NotNull(Assert.Single(await TakeAsync(keepAlive.ResponseStream, 1, cancellationToken)).Heartbeat);
            await keepAlive.RequestStream.WriteAsync(new Nn.Npln.Friends.V1.KeepAliveRequest
            {
                UpdatePresence = new Nn.Npln.Friends.V1.KeepAliveRequest.Types.UpdatePresence { Presence = new Nn.Npln.Friends.V1.Presence { Name = self + "/presence" } },
            }, cancellationToken);
            Assert.NotNull(Assert.Single(await TakeAsync(keepAlive.ResponseStream, 1, cancellationToken)).Heartbeat);
            await keepAlive.RequestStream.CompleteAsync();
        }

        // Обслуживания нет: поток открывается и держится сигналом.
        using (var maintenance = new MaintenanceGrpc.MaintenanceScheduleServiceClient(channel).SubscribeMaintenanceSchedules(
            new Nn.Npln.Maintenance.V1.SubscribeMaintenanceSchedulesRequest { Tenant = NplnTestServer.TenantResource }, caller, null, cancellationToken))
        {
            Assert.Single(await TakeAsync(maintenance.ResponseStream, 1, cancellationToken));
        }

        // Нарушений нет: ответ «не найдено» с подробностью, успешный пустой ответ роняет игру.
        var violation = await Assert.ThrowsAsync<RpcException>(
            async () => await new UserScreeningGrpc.UserScreeningClient(channel).GetViolationAsync(
                new Nn.Npln.Toyohr.V1.GetViolationRequest { Name = self + "/violations/0" }, caller));
        Assert.Equal(StatusCode.NotFound, violation.StatusCode);
        Assert.Equal(Nn.Npln.Errdetails.NError.Types.NotFoundDetailCode.NotFoundGeneric, NplnTestServer.ErrorDetail(violation)?.NotFoundDetailCode);

        // Пять выборок расписания на одном времени.
        var schedule = new ScheduleGrpc.ScheduleClient(channel);
        var versus = await schedule.SelectVsSchedulesAsync(new Nn.Npln.Toyohr.V1.SelectVsSchedulesRequest { Target = "default", CurrentTime = now }, caller);
        Assert.InRange(versus.Schedules.Count, 5, 12);
        var coop = await schedule.SelectCoopSchedulesAsync(new Nn.Npln.Toyohr.V1.SelectCoopSchedulesRequest { Target = "default", CurrentTime = now }, caller);
        Assert.NotEmpty(coop.Schedules);
        var season = await schedule.SelectSeasonSchedulesAsync(new Nn.Npln.Toyohr.V1.SelectSeasonSchedulesRequest { Tenant = NplnNames.CurrentTenant, CurrentTime = now }, caller);
        Assert.NotEmpty(season.Schedules);
        var league = await schedule.SelectLeagueSchedulesAsync(new Nn.Npln.Toyohr.V1.SelectLeagueSchedulesRequest { Target = "default", CurrentTime = now }, caller);
        Assert.Empty(league.Schedules);

        // Друзья: снимок с интервалом удержания; игрок без друзей получает запись самого себя.
        using (var friendStream = friends.SubscribeFriendUsers(new Nn.Npln.Friends.V1.SubscribeFriendUsersRequest { User = NplnNames.CurrentTenant + "/users/current" }, caller, null, cancellationToken))
        {
            var snapshot = Assert.Single(await TakeAsync(friendStream.ResponseStream, 1, cancellationToken));
            Assert.NotNull(snapshot.KeepAliveInterval);
            var account = Assert.Single(snapshot.FriendAccounts);
            var me = Assert.Single(account.Users);
            Assert.Equal(userName, NplnNames.LastSegment(me.FriendUser_));
        }

        // Сохранения ещё нет: «не найдено», игра уходит на экраны первого запуска.
        var missing = await Assert.ThrowsAsync<RpcException>(
            async () => await new CloudSaveGrpc.CloudSaveClient(channel).GetSaveRecordAsync(
                new Nn.Npln.Toyohr.V1.GetSaveRecordRequest { Name = NplnTestServer.TenantResource + "/saveRecords/" + userName }, caller));
        Assert.Equal(StatusCode.NotFound, missing.StatusCode);
        Assert.NotNull(NplnTestServer.ErrorDetail(missing));

        // Параметры подбора стоят на той же базе времени.
        await schedule.SelectVsParamsAsync(new Nn.Npln.Toyohr.V1.SelectVsParamsRequest { Target = "default", CurrentTime = now }, caller);

        // Присутствие: сначала сердечный сигнал с интервалом, затем отметка окончания перечисления
        // (снимок идёт между ними, только если перечислять есть что). Порядок снят с настоящих ответов.
        using (var presences = presence.SubscribePresences(
            new Nn.Npln.Friends.V1.SubscribePresencesRequest { User = NplnNames.CurrentTenant + "/users/current", Presences = { self + "/presence" } }, caller, null, cancellationToken))
        {
            var opening = await TakeAsync(presences.ResponseStream, 3, cancellationToken);
            Assert.NotEmpty(opening);
            Assert.Equal(Nn.Npln.Friends.V1.SubscribePresencesResponse.ResponseOneofCase.Heartbeat, opening[0].ResponseCase);
            Assert.Contains(opening, message => message.ResponseCase == Nn.Npln.Friends.V1.SubscribePresencesResponse.ResponseOneofCase.EnumerationDone);
        }

        // Шкафчик: игра опрашивает его каждые 8 секунд, пустой список принимается.
        var locker = await new LockerGrpc.LockerClient(channel).SelectDocumentsAsync(new Nn.Npln.Toyohr.V1.SelectDocumentsRequest { Tenant = NplnTestServer.TenantResource }, caller);
        Assert.Empty(locker.Documents);
    }

    private static async Task<List<T>> TakeAsync<T>(IAsyncStreamReader<T> stream, int count, CancellationToken cancellationToken)
    {
        var items = new List<T>(count);
        while (items.Count < count && await stream.MoveNext(cancellationToken).ConfigureAwait(false))
        {
            items.Add(stream.Current);
        }

        return items;
    }
}
