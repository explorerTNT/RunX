using Grpc.Core;
using Nn.Npln.Friends.V1;
using PresenceClient = Nn.Npln.Friends.V1.PresenceService.PresenceServiceClient;

namespace RunX.NplnTests.Social;

/// <summary>PresenceService.KeepAlive глазами консоли: контракт, таймер, ровно один ответ на обновление, молчание на подтверждение.</summary>
public sealed class PresenceKeepAliveTests
{
    /// <summary>Измеренные байты сердечного сигнала: интервал 30 с в поле 1, срок 50 с в поле 2.</summary>
    private const string HeartbeatBytes = "0a080a02081e12020832";

    private static readonly TimeSpan SlowBeat = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task KeepAlive_OpensWithContract_AndBeatsWithoutPings()
    {
        var context = await SocialTestServer.StartAsync(options => options.PresenceBeat = TimeSpan.FromMilliseconds(300));
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        using var channel = context.CreateChannel();
        using var call = new PresenceClient(channel).KeepAlive(me.Metadata);

        Assert.Equal("BidirectionalStreaming", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var reader = new SocialStreamReader<KeepAliveResponse>(call.ResponseStream);

        var opening = await reader.NextAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(TimeSpan.FromSeconds(30), opening.Heartbeat.Interval.ToTimeSpan());
        Assert.Equal(TimeSpan.FromSeconds(50), opening.Heartbeat.Deadline.ToTimeSpan());
        Assert.Equal(HeartbeatBytes, SocialTestMessages.Hex(opening));

        // Клиент, который ничего не отправляет, всё равно получает сигналы таймером.
        var beat = await reader.NextAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(HeartbeatBytes, SocialTestMessages.Hex(beat));
    }

    [Fact]
    public async Task KeepAlive_AnswersEachPresenceUpdateOnce_AndNeverAnAck()
    {
        var context = await SocialTestServer.StartAsync(options => options.PresenceBeat = SlowBeat);
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        using var channel = context.CreateChannel();
        using var call = new PresenceClient(channel).KeepAlive(me.Metadata);
        var reader = new SocialStreamReader<KeepAliveResponse>(call.ResponseStream);
        await reader.NextAsync(TimeSpan.FromSeconds(5));

        // Игра подтверждает каждый сигнал тут же: ответ на подтверждение превращается в петлю.
        for (var index = 0; index < 3; index++)
        {
            await call.RequestStream.WriteAsync(new KeepAliveRequest { Ack = new Ack() });
        }

        Assert.Null(await reader.NextOrNullAsync(TimeSpan.FromMilliseconds(400)));

        await call.RequestStream.WriteAsync(SocialTestMessages.PresenceUpdate(("status", "host")));
        Assert.Equal(HeartbeatBytes, SocialTestMessages.Hex(await reader.NextAsync(TimeSpan.FromSeconds(5))));
        Assert.Null(await reader.NextOrNullAsync(TimeSpan.FromMilliseconds(400)));

        await call.RequestStream.WriteAsync(SocialTestMessages.PresenceUpdate(("sessionId", "s-1")));
        Assert.Equal(HeartbeatBytes, SocialTestMessages.Hex(await reader.NextAsync(TimeSpan.FromSeconds(5))));
    }

    [Fact]
    public async Task KeepAlive_WithoutToken_StillBeats()
    {
        var context = await SocialTestServer.StartAsync();
        await using var _ = context.Server;
        using var channel = context.CreateChannel();
        using var call = new PresenceClient(channel).KeepAlive(NplnTestServer.TenantMetadata());

        var opening = await new SocialStreamReader<KeepAliveResponse>(call.ResponseStream).NextAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(HeartbeatBytes, SocialTestMessages.Hex(opening));
    }
}
