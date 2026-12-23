using Grpc.Core;
using Nn.Npln.Toyohr.V1;
using LobbyClient = Nn.Npln.Toyohr.V1.LobbyMessaging.LobbyMessagingClient;

namespace RunX.NplnTests.Social;

/// <summary>
/// nn.npln.toyohr.v1.LobbyMessaging глазами консоли: поток открывается сигналом удержания с маркером,
/// собственное сообщение NplnLogin возвращается, затем поток держится сигналами.
/// </summary>
public sealed class LobbyMessagingTests
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);

    [Fact]
    public async Task RecvMessage_OpensWithKeepAlive_EchoesOwnLogin_ThenBeats()
    {
        var context = await SocialTestServer.StartAsync(options => options.LobbyHeartbeat = TimeSpan.FromMilliseconds(200));
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        using var channel = context.CreateChannel();
        var client = new LobbyClient(channel);
        using var call = client.RecvMessage(new RecvMessageRequest { User = "tenants/current/users/" + me.UserName }, me.Metadata);

        Assert.Equal("ServerStreaming", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var reader = new SocialStreamReader<RecvMessageResponse>(call.ResponseStream);

        var opening = await reader.NextAsync(Soon);
        Assert.Equal(RecvMessageResponse.PayloadOneofCase.KeepAlive, opening.PayloadCase);
        Assert.Equal(TimeSpan.FromSeconds(60), opening.KeepAlive.IdleTimeout.ToTimeSpan());
        var openingCursor = SocialTestMessages.Cursor(opening.KeepAlive.MessageResumeToken);

        // Игра отправляет себе NplnLogin и выходит с экрана загрузки, только получив его обратно.
        await client.SendMessageAsync(new SendMessageRequest
        {
            User = "tenants/current/users/" + me.UserName,
            ReceiverUsers = { "tenants/current/users/" + me.UserName },
            MessageBody = new MessageBody { MessageType = "NplnLogin" },
        }, me.Metadata);

        var echoed = await reader.NextAsync(Soon);
        Assert.Equal(RecvMessageResponse.PayloadOneofCase.Message, echoed.PayloadCase);
        Assert.Equal("NplnLogin", echoed.Message.MessageBody.MessageType);
        // Отправитель: имя ресурса с настоящим тенантом, а не псевдоним current из запроса.
        Assert.Equal(me.Resource, echoed.Message.SenderUser);
        SocialTestMessages.AssertLater(openingCursor, SocialTestMessages.Cursor(echoed.Message.MessageResumeToken));
        Assert.InRange(DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(echoed.Message.SendTime.Seconds), TimeSpan.Zero, TimeSpan.FromMinutes(1));

        var beat = await reader.NextAsync(Soon);
        Assert.Equal(RecvMessageResponse.PayloadOneofCase.KeepAlive, beat.PayloadCase);
        SocialTestMessages.AssertLater(SocialTestMessages.Cursor(echoed.Message.MessageResumeToken), SocialTestMessages.Cursor(beat.KeepAlive.MessageResumeToken));
    }

    [Fact]
    public async Task RecvMessage_WithoutToken_IsUnauthenticated()
    {
        var context = await SocialTestServer.StartAsync();
        await using var _ = context.Server;
        using var channel = context.CreateChannel();
        using var call = new LobbyClient(channel).RecvMessage(new RecvMessageRequest(), NplnTestServer.TenantMetadata());

        var exception = await Assert.ThrowsAsync<RpcException>(() => new SocialStreamReader<RecvMessageResponse>(call.ResponseStream).NextAsync(Soon));

        Assert.Equal(StatusCode.Unauthenticated, exception.StatusCode);
        Assert.Equal(Nn.Npln.Errdetails.NError.Types.UnauthenticatedDetailCode.UnauthenticatedTokenInvalid, NplnTestServer.ErrorDetail(exception)?.UnauthenticatedDetailCode);
    }

    [Fact]
    public async Task SendMessage_ReachesOnlyTheNamedReceiver()
    {
        var context = await SocialTestServer.StartAsync();
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        var bob = await context.SignInSecondAsync();
        using var channel = context.CreateChannel();
        var client = new LobbyClient(channel);
        using var mine = client.RecvMessage(new RecvMessageRequest(), me.Metadata);
        using var bobs = client.RecvMessage(new RecvMessageRequest(), bob.Metadata);
        var myReader = new SocialStreamReader<RecvMessageResponse>(mine.ResponseStream);
        var bobReader = new SocialStreamReader<RecvMessageResponse>(bobs.ResponseStream);
        await myReader.NextAsync(Soon);
        await bobReader.NextAsync(Soon);

        await client.SendMessageAsync(new SendMessageRequest
        {
            ReceiverUsers = { "tenants/current/users/" + bob.UserName },
            MessageBody = new MessageBody { MessageType = "Invite" },
        }, me.Metadata);

        var delivered = await bobReader.NextAsync(Soon);
        Assert.Equal("Invite", delivered.Message.MessageBody.MessageType);
        Assert.Equal(me.Resource, delivered.Message.SenderUser);
        Assert.Null(await myReader.NextOrNullAsync(Quiet));
    }

    [Fact]
    public async Task SendLobbyMessage_ReachesOnlyListenersOfThatLobby()
    {
        var context = await SocialTestServer.StartAsync();
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        var bob = await context.SignInSecondAsync();
        var carol = await context.SignInThirdAsync();
        using var channel = context.CreateChannel();
        var client = new LobbyClient(channel);
        using var mine = client.RecvMessage(new RecvMessageRequest { Lobby = NplnTestServer.TenantResource + "/lobbies/alpha" }, me.Metadata);
        using var bobs = client.RecvMessage(new RecvMessageRequest { Lobby = NplnTestServer.TenantResource + "/lobbies/alpha" }, bob.Metadata);
        using var carols = client.RecvMessage(new RecvMessageRequest { Lobby = NplnTestServer.TenantResource + "/lobbies/beta" }, carol.Metadata);
        var myReader = new SocialStreamReader<RecvMessageResponse>(mine.ResponseStream);
        var bobReader = new SocialStreamReader<RecvMessageResponse>(bobs.ResponseStream);
        var carolReader = new SocialStreamReader<RecvMessageResponse>(carols.ResponseStream);
        await myReader.NextAsync(Soon);
        await bobReader.NextAsync(Soon);
        await carolReader.NextAsync(Soon);

        await client.SendLobbyMessageAsync(new SendLobbyMessageRequest
        {
            Lobby = NplnTestServer.TenantResource + "/lobbies/alpha",
            MessageBody = new MessageBody { MessageType = "Lobby" },
        }, me.Metadata);

        Assert.Equal("Lobby", (await bobReader.NextAsync(Soon)).Message.MessageBody.MessageType);
        Assert.Equal("Lobby", (await myReader.NextAsync(Soon)).Message.MessageBody.MessageType);
        Assert.Null(await carolReader.NextOrNullAsync(Quiet));
    }
}
