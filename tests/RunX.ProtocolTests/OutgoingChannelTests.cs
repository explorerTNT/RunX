using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки исходящего канала: очередь подтверждений, порядок регистрации и зеркалирование
/// подтверждений.
/// </summary>
public class OutgoingChannelTests
{
    [Fact]
    public async Task SendDataAsync_RegistersPacketBeforeItIsSent()
    {
        // Подтверждение приходит в момент отправки, раньше, чем отправка возвращается.
        // Если зарегистрировать пакет после отправки, он навсегда останется ждать ретрансмиссии.
        OutgoingChannel channel = null!;
        var transport = new CallbackTransport(() => channel!.Acknowledge(1));
        channel = CreateChannel(transport);

        Assert.True(await channel.SendDataAsync(new byte[] { 1 }, CancellationToken.None));
        Assert.Equal(0, channel.PendingCount);
    }

    [Fact]
    public async Task SendDataAsync_WhenWindowIsFull_ReturnsFalse()
    {
        var channel = CreateChannel(new CallbackTransport(() => { }), maxPending: 1);
        await channel.SendDataAsync(new byte[] { 1 }, CancellationToken.None);

        Assert.False(await channel.SendDataAsync(new byte[] { 2 }, CancellationToken.None));
        Assert.Equal(1, channel.PendingCount);
    }

    [Fact]
    public async Task SendDataAsync_AcknowledgeSurvivesCounterWraparound()
    {
        var channel = CreateChannel(new CallbackTransport(() => { }));

        // Счётчик подводится к завороту: следующими идут номера 65534, 65535, 0, 1, 2, 3.
        for (var index = 0; index < 65533; index++)
        {
            await channel.SendDataAsync(new byte[] { 1 }, CancellationToken.None);
            channel.Acknowledge((ushort)(index + 1));
        }

        for (var index = 0; index < 6; index++)
        {
            await channel.SendDataAsync(new byte[] { 2 }, CancellationToken.None);
        }

        channel.Acknowledge(1);

        // Ждут подтверждения только пакеты 2 и 3.
        Assert.Equal(2, channel.PendingCount);
    }

    [Fact]
    public async Task SendAckAsync_MirrorsTypeFragmentAndPacketId()
    {
        var transport = new CallbackTransport(() => { });
        var channel = CreateChannel(transport);
        channel.SetRoute(new PrudpRoute(1, 2, 3, 4));
        var acknowledged = PrudpTestData.Fragment(0x0304, 7, new byte[] { 1 });
        acknowledged.Type = PrudpPacketType.Ping;

        await channel.SendAckAsync(acknowledged, CancellationToken.None);

        var ack = PrudpTestData.DecodeSingle(Assert.Single(transport.Sent));
        Assert.Equal(PrudpPacketType.Ping, ack.Type);
        Assert.Equal(PrudpFlags.Ack, ack.Flags);
        Assert.Equal(7, ack.FragmentId);
        Assert.Equal(0x0304, ack.PacketId);
        Assert.Equal(new PrudpRoute(1, 2, 3, 4), new PrudpRoute(ack.SourceType, ack.SourcePort, ack.DestType, ack.DestPort));
    }

    private static OutgoingChannel CreateChannel(ITransportConnection transport, int maxPending = 256) =>
        new(
            transport,
            TestSupport.Services,
            new NexServerOptions { FragmentPacing = TimeSpan.Zero, MaxPendingPackets = maxPending },
            new ManualClock());
}
