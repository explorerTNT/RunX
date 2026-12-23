using System.Text;
using Grpc.Core;
using RunX.Npln.Domain;
using Nn.Npln.Common;
using Nn.Npln.Friends.V1;
using PresenceClient = Nn.Npln.Friends.V1.PresenceService.PresenceServiceClient;

namespace RunX.NplnTests.Social;

/// <summary>
/// PresenceService.SubscribePresences глазами консоли: снимок, окончание перечисления, затем изменения,
/// а маркер возобновления описывает весь набор друзей.
/// </summary>
public sealed class PresenceSubscriptionTests
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);

    [Fact]
    public async Task SubscribePresences_FreshAccount_HeartbeatThenEnumerationDone()
    {
        var context = await SocialTestServer.StartAsync();
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        using var channel = context.CreateChannel();
        using var call = new PresenceClient(channel).SubscribePresences(new SubscribePresencesRequest(), me.Metadata);

        Assert.Equal("ServerStreaming", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var reader = new SocialStreamReader<SubscribePresencesResponse>(call.ResponseStream);

        // Измеренные байты: сигнал {30 с, 50 с}, затем пустое окончание перечисления, между ними ничего.
        Assert.Equal("1a080a02081e12020832", SocialTestMessages.Hex(await reader.NextAsync(Soon)));
        Assert.Equal("1200", SocialTestMessages.Hex(await reader.NextAsync(Soon)));
        Assert.Null(await reader.NextOrNullAsync(Quiet));
    }

    [Fact]
    public async Task SubscribePresences_PushesChanges_AndTokenDescribesTheWholeSet()
    {
        var context = await SocialTestServer.StartAsync();
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        var bob = await context.SignInSecondAsync();
        var carol = await context.SignInThirdAsync();
        context.Directory.SetFriends(me.UserName, SocialTestContext.SecondProfile, SocialTestContext.ThirdProfile);
        using var channel = context.CreateChannel();
        var client = new PresenceClient(channel);
        using var call = client.SubscribePresences(new SubscribePresencesRequest(), me.Metadata);
        var reader = new SocialStreamReader<SubscribePresencesResponse>(call.ResponseStream);

        await reader.NextAsync(Soon);
        var opening = await reader.NextAsync(Soon);
        Assert.Equal(SubscribePresencesResponse.ResponseOneofCase.Presences, opening.ResponseCase);
        Assert.Equal(2, opening.Presences.Presences_.Count);
        Assert.All(opening.Presences.Presences_, presence => Assert.Equal(Nn.Npln.Friends.V1.State.Offline, presence.State));
        var token = opening.Presences.ResumeToken;
        var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(token));
        Assert.Contains(bob.UserName, decoded);
        Assert.Contains(carol.UserName, decoded);
        Assert.Equal(SubscribePresencesResponse.ResponseOneofCase.EnumerationDone, (await reader.NextAsync(Soon)).ResponseCase);

        // Друг входит в сеть: подписка слышит об этом сразу, а не по опросу.
        var bobAlive = client.KeepAlive(bob.Metadata);
        var bobReader = new SocialStreamReader<KeepAliveResponse>(bobAlive.ResponseStream);
        await bobReader.NextAsync(Soon);
        var online = Single(await reader.NextAsync(Soon));
        Assert.Equal(Nn.Npln.Friends.V1.State.Online, online.State);
        Assert.Equal(SocialNames.Presence(NplnTestServer.TenantResource, bob.UserName), online.Name);

        // Опубликованный атрибут: отдельное изменение, и частичные обновления сливаются.
        await bobAlive.RequestStream.WriteAsync(SocialTestMessages.PresenceUpdate(("status", "host")));
        await bobReader.NextAsync(Soon);
        Assert.Equal("host", Single(await reader.NextAsync(Soon)).Attributes["status"].StringValue);
        await bobAlive.RequestStream.WriteAsync(SocialTestMessages.PresenceUpdate(("sessionId", "s-1")));
        await bobReader.NextAsync(Soon);
        var merged = Single(await reader.NextAsync(Soon));
        Assert.Equal("host", merged.Attributes["status"].StringValue);
        Assert.Equal("s-1", merged.Attributes["sessionId"].StringValue);

        // Обрыв потока: игрок уходит из сети, и друг это видит.
        bobAlive.Dispose();
        var offline = Single(await reader.NextAsync(Soon));
        Assert.Equal(Nn.Npln.Friends.V1.State.Offline, offline.State);
        Assert.Empty(offline.Attributes);
        Assert.Null(await reader.NextOrNullAsync(Quiet));
    }

    [Fact]
    public async Task SubscribePresences_ChangeMessage_TokenCoversWholeSetNotDelta()
    {
        var context = await SocialTestServer.StartAsync();
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        var bob = await context.SignInSecondAsync();
        var carol = await context.SignInThirdAsync();
        context.Directory.SetFriends(me.UserName, SocialTestContext.SecondProfile, SocialTestContext.ThirdProfile);
        using var channel = context.CreateChannel();
        var client = new PresenceClient(channel);
        using var call = client.SubscribePresences(new SubscribePresencesRequest(), me.Metadata);
        var reader = new SocialStreamReader<SubscribePresencesResponse>(call.ResponseStream);
        await reader.NextAsync(Soon);
        var opening = await reader.NextAsync(Soon);
        await reader.NextAsync(Soon);

        var bobAlive = client.KeepAlive(bob.Metadata);
        await new SocialStreamReader<KeepAliveResponse>(bobAlive.ResponseStream).NextAsync(Soon);

        var change = await reader.NextAsync(Soon);
        Assert.Single(change.Presences.Presences_);
        // Маркер изменения описывает весь набор, который клиент держит, а не только изменение.
        Assert.Equal(opening.Presences.ResumeToken, change.Presences.ResumeToken);
        var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(change.Presences.ResumeToken));
        Assert.Contains(carol.UserName, decoded);
        Assert.NotEqual(change.Presences.ResumeToken, NplnPresenceResumeToken.Encode([bob.UserName]));
        bobAlive.Dispose();
    }

    [Fact]
    public async Task SubscribePresences_NamedPresences_GetOnlyThose()
    {
        var context = await SocialTestServer.StartAsync();
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        var bob = await context.SignInSecondAsync();
        var carol = await context.SignInThirdAsync();
        context.Directory.SetFriends(me.UserName, SocialTestContext.SecondProfile, SocialTestContext.ThirdProfile);
        using var channel = context.CreateChannel();
        var client = new PresenceClient(channel);
        using var call = client.SubscribePresences(new SubscribePresencesRequest { Presences = { SocialNames.Presence(NplnTestServer.TenantResource, bob.UserName) } }, me.Metadata);
        var reader = new SocialStreamReader<SubscribePresencesResponse>(call.ResponseStream);

        await reader.NextAsync(Soon);
        var opening = await reader.NextAsync(Soon);
        var presence = Single(opening);
        Assert.Equal(SocialNames.Presence(NplnTestServer.TenantResource, bob.UserName), presence.Name);
        Assert.DoesNotContain(carol.UserName, Encoding.UTF8.GetString(Convert.FromBase64String(opening.Presences.ResumeToken)));
        await reader.NextAsync(Soon);

        // Неназванный друг не попадает в адресную подписку: иначе курсор клиента расходится.
        var carolAlive = client.KeepAlive(carol.Metadata);
        await new SocialStreamReader<KeepAliveResponse>(carolAlive.ResponseStream).NextAsync(Soon);
        Assert.Null(await reader.NextOrNullAsync(Quiet));

        var bobAlive = client.KeepAlive(bob.Metadata);
        await new SocialStreamReader<KeepAliveResponse>(bobAlive.ResponseStream).NextAsync(Soon);
        var online = Single(await reader.NextAsync(Soon));
        Assert.Equal(SocialNames.Presence(NplnTestServer.TenantResource, bob.UserName), online.Name);
        Assert.Equal(Nn.Npln.Friends.V1.State.Online, online.State);
        carolAlive.Dispose();
        bobAlive.Dispose();
    }

    [Fact]
    public async Task SubscribePresences_HeartbeatKeepsTheStreamOpen()
    {
        var context = await SocialTestServer.StartAsync(options =>
        {
            options.PresenceHeartbeatInterval = TimeSpan.FromMilliseconds(300);
            options.PresencePollInterval = TimeSpan.FromMilliseconds(200);
        });
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        using var channel = context.CreateChannel();
        using var call = new PresenceClient(channel).SubscribePresences(new SubscribePresencesRequest(), me.Metadata);
        var reader = new SocialStreamReader<SubscribePresencesResponse>(call.ResponseStream);

        var opening = await reader.NextAsync(Soon);
        await reader.NextAsync(Soon);

        // Без событий поток держится сердечными сигналами и не закрывается.
        var beats = await reader.CollectAsync(TimeSpan.FromSeconds(2));
        Assert.NotEmpty(beats);
        Assert.All(beats, beat => Assert.Equal(SocialTestMessages.Hex(opening), SocialTestMessages.Hex(beat)));
    }

    private static Presence Single(SubscribePresencesResponse response)
    {
        Assert.Equal(SubscribePresencesResponse.ResponseOneofCase.Presences, response.ResponseCase);
        return Assert.Single(response.Presences.Presences_);
    }
}
