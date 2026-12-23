using System.Buffers.Text;
using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.DependencyInjection;
using Nn.Npln.Gamesync.V1;
using RunX.Npln.Domain;
using RunX.Npln.Ports.Sessions;

namespace RunX.NplnTests.Sessions;

/// <summary>Место игрока в комнате: сессия, его сессия пользователя и токен, которым он подключается к службе сессий.</summary>
public sealed record SessionTestSeat(string GameSessionName, string UserSessionName, string IdToken)
{
    public string GameSessionId => NplnNames.LastSegment(GameSessionName);

    public string UserSessionId => NplnNames.LastSegment(UserSessionName);

    /// <summary>Подключает игрока к службе сессий и возвращает токен допуска.</summary>
    public async Task<string> ConnectAsync(GrpcChannel channel)
    {
        var response = await new Gamesync.GamesyncClient(channel).IssueTokenAsync(
            new IssueTokenRequest { UserSession = UserSessionName, MatchmakingIdToken = IdToken },
            NplnTestServer.TenantMetadata()).ConfigureAwait(false);
        return response.Token.AccessToken;
    }

    /// <summary>Метаданные вызова службы сессий: игра подключается к ней с токеном допуска.</summary>
    public static Metadata Link(string accessToken) =>
        new() { { "npln-tenant-id", NplnTestServer.TenantId }, { "authorization", "Bearer " + accessToken } };

    /// <summary>Запрос цели наблюдения KeepUserSession.</summary>
    public static KeepUserSessionRequest Watch(string targetId, string? collection, params string[] documents)
    {
        var target = new Target { Name = targetId };
        if (collection is not null)
        {
            target.Collection = new CollectionTarget { Collection = collection };
        }
        else
        {
            target.Documents = new DocumentsTarget { Documents = { documents } };
        }

        return new KeepUserSessionRequest { UpdateTarget = new UpdateTargetRequest { Target = target } };
    }

    /// <summary>Читает поток до признака конца перечисления цели и возвращает всё прочитанное.</summary>
    public static async Task<List<KeepUserSessionResponse>> UntilListedAsync(
        AsyncDuplexStreamingCall<KeepUserSessionRequest, KeepUserSessionResponse> stream,
        string targetId)
    {
        var responses = new List<KeepUserSessionResponse>();
        for (var guard = 0; guard < 30; guard++)
        {
            var response = await NextAsync(stream.ResponseStream);
            Assert.NotNull(response);
            responses.Add(response!);
            if (response.TargetChange is { TargetChangeType: TargetChange.Types.TargetChangeType.Listed, TargetId: var id } && id == targetId)
            {
                return responses;
            }
        }

        throw new InvalidOperationException("поток не сообщил о конце перечисления");
    }

    /// <summary>Подключает игрока к службе сессий: токен допуска и метаданные его вызовов.</summary>
    public static async Task<Metadata> OpenAsync(GrpcChannel channel, SessionTestSeat seat) =>
        Link(await seat.ConnectAsync(channel));

    /// <summary>Заявки JWT токена сессии: игра разбирает их сама.</summary>
    public static string Payload(string jwt) => Encoding.UTF8.GetString(Base64Url.DecodeFromChars(jwt.Split('.')[1]));

    /// <summary>Следующее сообщение потока или null, если его нет дольше предела.</summary>
    public static async Task<T?> NextAsync<T>(IAsyncStreamReader<T> reader, int limitMilliseconds = 5000) where T : class
    {
        var moving = reader.MoveNext();
        if (await Task.WhenAny(moving, Task.Delay(limitMilliseconds)).ConfigureAwait(false) != moving)
        {
            return null;
        }

        return await moving.ConfigureAwait(false) ? reader.Current : null;
    }
}
