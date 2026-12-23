using Grpc.Core;
using Nn.Npln.Messaging.V1;
using MessagingClient = Nn.Npln.Messaging.V1.Messaging.MessagingClient;

namespace RunX.NplnTests.Social;

/// <summary>
/// nn.npln.messaging.v1.Messaging глазами консоли: сигнал удержания сразу, сообщения с подтверждением
/// ждут подтверждения, подтверждение возвращается отправителю.
/// </summary>
public sealed class MessagingTests
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);

    [Fact]
    public async Task RecvMessage_OpensWithIdleTimeout_ThenKeepsBeating()
    {
        var context = await SocialTestServer.StartAsync(options => options.MessageBeat = TimeSpan.FromMilliseconds(200));
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        using var channel = context.CreateChannel();
        using var call = new MessagingClient(channel).RecvMessage(new RecvMessageRequest { User = "tenants/current/users/current" }, me.Metadata);

        Assert.Equal("ServerStreaming", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var reader = new SocialStreamReader<RecvMessageResponse>(call.ResponseStream);

        var opening = await reader.NextAsync(Soon);
        Assert.Equal(RecvMessageResponse.ReplyOneofCase.KeepAlive, opening.ReplyCase);
        Assert.Equal(TimeSpan.FromSeconds(95), opening.KeepAlive.IdleTimeout.ToTimeSpan());

        // Без событий поток держится сигналами удержания и не закрывается.
        var beats = await reader.CollectAsync(TimeSpan.FromSeconds(2));
        Assert.NotEmpty(beats);
        Assert.All(beats, beat =>
        {
            Assert.Equal(RecvMessageResponse.ReplyOneofCase.KeepAlive, beat.ReplyCase);
            Assert.Equal(TimeSpan.Zero, beat.KeepAlive.IdleTimeout.ToTimeSpan());
        });
    }

    [Fact]
    public async Task RecvMessage_ForAnotherUser_IsPermissionDenied_AndWithoutToken_Unauthenticated()
    {
        var context = await SocialTestServer.StartAsync();
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        var bob = await context.SignInSecondAsync();
        using var channel = context.CreateChannel();
        var client = new MessagingClient(channel);
        using var foreign = client.RecvMessage(new RecvMessageRequest { User = bob.Resource }, me.Metadata);
        using var anonymous = client.RecvMessage(new RecvMessageRequest(), NplnTestServer.TenantMetadata());

        var denied = await Assert.ThrowsAsync<RpcException>(() => new SocialStreamReader<RecvMessageResponse>(foreign.ResponseStream).NextAsync(Soon));
        var refused = await Assert.ThrowsAsync<RpcException>(() => new SocialStreamReader<RecvMessageResponse>(anonymous.ResponseStream).NextAsync(Soon));

        Assert.Equal(StatusCode.PermissionDenied, denied.StatusCode);
        Assert.Equal(StatusCode.Unauthenticated, refused.StatusCode);
        Assert.Equal(Nn.Npln.Errdetails.NError.Types.UnauthenticatedDetailCode.UnauthenticatedTokenInvalid, NplnTestServer.ErrorDetail(refused)?.UnauthenticatedDetailCode);
    }

    [Fact]
    public async Task SendMessage_RejectsBadRequests_AndStrangers()
    {
        var context = await SocialTestServer.StartAsync();
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        var carol = await context.SignInThirdAsync();
        using var channel = context.CreateChannel();
        var client = new MessagingClient(channel);
        var current = "tenants/current/users/current";

        async Task AssertRejectedAsync(SendMessageRequest request, StatusCode status)
        {
            var exception = await Assert.ThrowsAsync<RpcException>(async () => await client.SendMessageAsync(request, me.Metadata));
            Assert.Equal(status, exception.StatusCode);
            Assert.NotNull(NplnTestServer.ErrorDetail(exception));
        }

        await AssertRejectedAsync(new SendMessageRequest { User = current }, StatusCode.InvalidArgument);
        await AssertRejectedAsync(new SendMessageRequest { User = current, ReceiverUsers = { Enumerable.Repeat(current, 17) } }, StatusCode.InvalidArgument);
        await AssertRejectedAsync(new SendMessageRequest { User = current, ReceiverUsers = { current }, MessageBody = new MessageBody { MessageType = new string('x', 16 * 1024 + 1) } }, StatusCode.InvalidArgument);
        // Посторонний: не друг и не в общей сессии.
        await AssertRejectedAsync(new SendMessageRequest { User = current, ReceiverUsers = { carol.Resource } }, StatusCode.PermissionDenied);
        // Поле user называет другого игрока.
        await AssertRejectedAsync(new SendMessageRequest { User = carol.Resource, ReceiverUsers = { current } }, StatusCode.PermissionDenied);
    }

    [Fact]
    public async Task Messages_WaitForAck_AndAckReachesTheSender()
    {
        var context = await SocialTestServer.StartAsync();
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        var bob = await context.SignInSecondAsync();
        var carol = await context.SignInThirdAsync();
        context.Directory.SetFriends(me.UserName, SocialTestContext.SecondProfile);
        using var channel = context.CreateChannel();
        var client = new MessagingClient(channel);

        // Сообщение себе: так игрок проверяет собственный поток.
        using var mine = client.RecvMessage(new RecvMessageRequest { User = "tenants/current/users/current" }, me.Metadata);
        var myReader = new SocialStreamReader<RecvMessageResponse>(mine.ResponseStream);
        await myReader.NextAsync(Soon);
        await client.SendMessageAsync(new SendMessageRequest { User = "tenants/current/users/current", ReceiverUsers = { "tenants/current/users/current" }, MessageBody = new MessageBody { MessageType = "Self" } }, me.Metadata);
        var own = await myReader.NextAsync(Soon);
        Assert.Equal("Self", own.Message.MessageBody.MessageType);
        Assert.Equal(me.Resource, own.Message.SenderUser);
        Assert.False(string.IsNullOrEmpty(own.Message.MessageBody.MessageRequestId));

        // Сообщение с подтверждением доставляется другу.
        using var bobs = client.RecvMessage(new RecvMessageRequest { User = "tenants/current/users/current" }, bob.Metadata);
        var bobReader = new SocialStreamReader<RecvMessageResponse>(bobs.ResponseStream);
        await bobReader.NextAsync(Soon);
        await client.SendMessageAsync(new SendMessageRequest { User = "tenants/current/users/current", ReceiverUsers = { bob.Resource }, MessageBody = new MessageBody { MessageRequestId = "m1", NeedAck = true, MessageType = "Invite" } }, me.Metadata);
        var first = (await bobReader.NextAsync(Soon)).Message;
        Assert.Equal("m1", first.MessageBody.MessageRequestId);
        Assert.Equal(me.Resource, first.SenderUser);
        Assert.False(string.IsNullOrEmpty(first.MessageResumeToken));

        // Неподтверждённое сообщение приходит снова на новом потоке, а после точки возобновления не приходит.
        using var again = client.RecvMessage(new RecvMessageRequest { User = "tenants/current/users/current" }, bob.Metadata);
        var againReader = new SocialStreamReader<RecvMessageResponse>(again.ResponseStream);
        await againReader.NextAsync(Soon);
        Assert.Equal("m1", (await againReader.NextAsync(Soon)).Message.MessageBody.MessageRequestId);
        using var resumed = client.RecvMessage(new RecvMessageRequest { User = "tenants/current/users/current", MessageResumeToken = first.MessageResumeToken }, bob.Metadata);
        var resumedReader = new SocialStreamReader<RecvMessageResponse>(resumed.ResponseStream);
        Assert.Equal(RecvMessageResponse.ReplyOneofCase.KeepAlive, (await resumedReader.NextAsync(Soon)).ReplyCase);
        Assert.Null(await resumedReader.NextOrNullAsync(Quiet));

        // Подтверждение доходит отправителю его потоком и называет получателя; подделка третьим игроком ничего не делает.
        await client.SendAckAsync(new SendAckRequest { User = "tenants/current/users/current", Acks = { new AckBody { MessageRequestId = "m1", SenderUser = me.Resource } } }, carol.Metadata);
        Assert.Null(await myReader.NextOrNullAsync(Quiet));
        await client.SendAckAsync(new SendAckRequest { User = "tenants/current/users/current", Acks = { new AckBody { MessageRequestId = "m1", SenderUser = me.Resource } } }, bob.Metadata);

        var ack = await myReader.NextAsync(Soon);
        Assert.Equal(RecvMessageResponse.ReplyOneofCase.Ack, ack.ReplyCase);
        Assert.Equal("m1", ack.Ack.Ack.MessageRequestId);
        Assert.Equal(me.Resource, ack.Ack.Ack.SenderUser);
        Assert.Equal(bob.Resource, ack.Ack.ReceiverUser);
        Assert.False(string.IsNullOrEmpty(ack.Ack.AckResumeToken));

        // Подтверждённое сообщение из очереди снято.
        using var afterAck = client.RecvMessage(new RecvMessageRequest { User = "tenants/current/users/current" }, bob.Metadata);
        var afterReader = new SocialStreamReader<RecvMessageResponse>(afterAck.ResponseStream);
        await afterReader.NextAsync(Soon);
        Assert.Null(await afterReader.NextOrNullAsync(Quiet));
    }
}
