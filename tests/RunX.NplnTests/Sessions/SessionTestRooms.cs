using Grpc.Core;
using Grpc.Net.Client;
using Nn.Npln.Common;
using Nn.Npln.Gamesync.V1;
using Nn.Npln.Matchmaking.V1;

namespace RunX.NplnTests.Sessions;

/// <summary>Действия теста над комнатами в том порядке, в каком их делает игра.</summary>
public static class SessionTestRooms
{
    public const string PrivateBattle = "private_match_config";

    public const string Duo = "join_room_2_no_referee_config";

    /// <summary>Хост создаёт комнату и доводит билет до SUCCEEDED: так игра получает сессию и токен.</summary>
    public static async Task<GameSessionCreationTicket> CreateAsync(
        GrpcChannel channel,
        SessionTestPlayer player,
        string config = PrivateBattle,
        Action<CreateGameSessionCreationTicketRequest>? shape = null)
    {
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var request = new CreateGameSessionCreationTicketRequest
        {
            GameSessionCreationTicket = new GameSessionCreationTicket
            {
                MatchmakingConfig = config.Length == 0 ? string.Empty : "tenants/current/matchmakingConfigs/" + config,
                GameSession = new GameSession(),
            },
        };
        shape?.Invoke(request);
        var created = await client.CreateGameSessionCreationTicketAsync(request, player.Caller).ConfigureAwait(false);
        using var call = client.TrackGameSessionCreationTicket(
            new TrackGameSessionCreationTicketRequest { Name = created.Name }, player.Caller);
        GameSessionCreationTicket? last = null;
        await foreach (var ticket in call.ResponseStream.ReadAllAsync().ConfigureAwait(false))
        {
            last = ticket;
        }

        Assert.Equal(GameSessionCreationTicket.Types.State.Succeeded, last?.State);
        return last!;
    }

    /// <summary>Операция записи документа с полями.</summary>
    public static UpdateDocumentRequest Update(string name, params (string Key, Value Value)[] pairs)
    {
        var document = new Document { Name = name, Fields = new MapValue() };
        foreach (var (key, value) in pairs)
        {
            document.Fields.Fields[key] = value;
        }

        return new UpdateDocumentRequest { Document = document };
    }

    public static Value Text(string text) => new() { StringValue = text };

    public static Value Number(long value) => new() { IntegerValue = value };

    /// <summary>Комната хоста с вошедшим гостем, оба подключены к службе сессий.</summary>
    public static async Task<(SessionTestSeat Host, SessionTestSeat Guest, Metadata HostLink, Metadata GuestLink)> PairAsync(
        GrpcChannel channel,
        SessionTestHost host,
        SessionTestPlayer guest)
    {
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var hostSeat = SeatOf(await CreateAsync(channel, host.Host).ConfigureAwait(false));
        var guestSeat = SeatOf(await client.JoinGameSessionAsync(new JoinGameSessionRequest { Name = hostSeat.GameSessionName }, guest.Caller).ConfigureAwait(false));
        return (hostSeat, guestSeat, await SessionTestSeat.OpenAsync(channel, hostSeat).ConfigureAwait(false), await SessionTestSeat.OpenAsync(channel, guestSeat).ConfigureAwait(false));
    }

    /// <summary>Отслеживает билет и возвращает ошибку потока. Падает, если поток завершился без ошибки.</summary>
    public static async Task<RpcException> TrackFailsAsync(GrpcChannel channel, string name, Metadata metadata)
    {
        using var call = new GameSessionService.GameSessionServiceClient(channel)
            .TrackGameSessionCreationTicket(new TrackGameSessionCreationTicketRequest { Name = name }, metadata);
        try
        {
            await foreach (var _ in call.ResponseStream.ReadAllAsync().ConfigureAwait(false))
            {
            }
        }
        catch (RpcException exception)
        {
            return exception;
        }

        throw new InvalidOperationException("поток билета не вернул ошибку");
    }

    /// <summary>Дожидается условия, проверяя его каждые 50 мс, или возвращает false после заданного числа попыток (сто это пять секунд).</summary>
    public static async Task<bool> WaitUntilAsync(Func<Task<bool>> condition, int attempts = 100)
    {
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            if (await condition().ConfigureAwait(false))
            {
                return true;
            }

            await Task.Delay(50).ConfigureAwait(false);
        }

        return false;
    }

    /// <summary>Ошибка вызова или null, если вызов удался.</summary>
    public static async Task<RpcException?> FailureAsync(Func<Task> call)
    {
        try
        {
            await call().ConfigureAwait(false);
            return null;
        }
        catch (RpcException exception)
        {
            return exception;
        }
    }

    public static SessionTestSeat SeatOf(GameSessionCreationTicket ticket, int index = 0) =>
        new(ticket.GameSession.Name, ticket.MatchedUserSessions[index].UserSession, ticket.MatchedUserSessions[index].MatchmakingIdToken);

    public static SessionTestSeat SeatOf(JoinGameSessionResponse joined, int index = 0) =>
        new(joined.GameSession.Name, joined.MatchedUserSessions[index].UserSession, joined.MatchedUserSessions[index].MatchmakingIdToken);
}
