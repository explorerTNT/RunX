using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>Создание комнаты: билет, его отслеживание и отмена, а также чтение комнаты и её сессий пользователей.</summary>
public sealed class NplnRoomCommands(NplnSessionRunner runner, NplnSessionsOptions options, TimeProvider clock, ILogger<NplnRoomCommands> logger)
{
    public async Task<GameSessionCreationTicket> CreateAsync(CreateGameSessionCreationTicketRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var ticket = await runner.RunAsync(state => state.Creation.Begin(call, request)).ConfigureAwait(false);
        logger.LogInformation("CreateGameSessionCreationTicket: комната создана, конфигурация {Config}", ticket.MatchmakingConfig);
        return ticket;
    }

    /// <summary>Поток PENDING, затем SUCCEEDED: игра рассматривает билет как готовый, только когда поток закрылся без ошибки.</summary>
    public async Task TrackAsync(
        TrackGameSessionCreationTicketRequest request,
        IServerStreamWriter<GameSessionCreationTicket> responses,
        ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var ticket = await runner.RunAsync(state => state.Creation.OpenTracking(request.Name, call.UserName!)).ConfigureAwait(false);
        if (ticket is null)
        {
            // Неизвестный билет не ошибка: игра получает от потока состояние FAILED.
            await responses.WriteAsync(new GameSessionCreationTicket { Name = request.Name, State = GameSessionCreationTicket.Types.State.Failed }, context.CancellationToken).ConfigureAwait(false);
            return;
        }

        if (ticket.State == GameSessionCreationTicket.Types.State.Pending)
        {
            await responses.WriteAsync(ticket.Describe(GameSessionCreationTicket.Types.State.Pending), context.CancellationToken).ConfigureAwait(false);
            if (options.TrackPause > TimeSpan.Zero)
            {
                await Task.Delay(options.TrackPause, clock, context.CancellationToken).ConfigureAwait(false);
            }
        }

        var final = await runner.RunAsync(state => state.Creation.FinishTracking(ticket.Id)).ConfigureAwait(false);
        await responses.WriteAsync(final, context.CancellationToken).ConfigureAwait(false);
    }

    public async Task<Empty> CancelAsync(CancelGameSessionCreationTicketRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        await runner.RunAsync(state => state.Creation.Cancel(request.Name, call.UserName!)).ConfigureAwait(false);
        return new Empty();
    }

    /// <summary>Пароль комнаты видит только её участник.</summary>
    public Task<GameSession> GetAsync(GetGameSessionRequest request, ServerCallContext context)
    {
        var call = NplnCalls.From(context);
        return runner.RunAsync(state => NplnRoomViews.Describe(state.Rooms.Require(request.Name), call.UserName));
    }

    /// <summary>Отсутствующие комнаты пропускаются: игра показывает то, что нашлось.</summary>
    public async Task<BatchGetGameSessionsResponse> BatchAsync(BatchGetGameSessionsRequest request, ServerCallContext context)
    {
        var call = NplnCalls.From(context);
        var response = new BatchGetGameSessionsResponse();
        await runner.RunAsync(state =>
        {
            foreach (var name in request.Names)
            {
                if (state.Rooms.Find(NplnSessionNames.IdIn(name, NplnSessionNames.GameSessions)) is { } room)
                {
                    response.GameSessions.Add(NplnRoomViews.Describe(room, call.UserName));
                }
            }

            return 0;
        }).ConfigureAwait(false);
        return response;
    }

    public Task<ListUserSessionsResponse> ListUserSessionsAsync(ListUserSessionsRequest request, ServerCallContext context)
    {
        _ = NplnCalls.From(context);
        return runner.RunAsync(state =>
        {
            var room = state.Rooms.Require(request.Parent);
            var response = new ListUserSessionsResponse();
            foreach (var member in room.Members)
            {
                response.UserSessions.Add(NplnRoomViews.Describe(room, member));
            }

            return response;
        });
    }

    public Task<UserSession> GetUserSessionAsync(GetUserSessionRequest request, ServerCallContext context)
    {
        _ = NplnCalls.From(context);
        var id = NplnSessionNames.IdIn(request.Name, NplnSessionNames.UserSessions)
            ?? throw NplnRefusals.ToRpc(NplnRefusals.Malformed("user session", request.Name));
        return runner.RunAsync(state =>
        {
            foreach (var room in state.Rooms.All)
            {
                if (room.MemberBySession(id) is { } member)
                {
                    return NplnRoomViews.Describe(room, member);
                }
            }

            throw NplnRefusals.Missing("UserSession", request.Name);
        });
    }
}
