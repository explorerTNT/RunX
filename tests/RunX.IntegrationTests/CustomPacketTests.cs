using RunX.IntegrationTests.Support;
using RunX.Protocol;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests;

/// <summary>
/// Сквозные проверки нестандартного типа пакета на настоящем транспорте: пакет типа 8
/// обрабатывается только зарегистрированным обработчиком, который сам решает, подтверждать ли.
/// </summary>
public class CustomPacketTests
{
    private static PrudpPacket Type8(ushort packetId = 0x0304, PrudpFlags flags = PrudpFlags.NeedAck) => new()
    {
        Type = (PrudpPacketType)8,
        Flags = flags,
        SourceType = TestPackets.ClientType,
        SourcePort = TestPackets.ClientPort,
        DestType = TestPackets.ServerType,
        DestPort = TestPackets.ServerPort,
        FragmentId = 3,
        PacketId = packetId,
        Payload = [0xAA, 0xBB],
    };

    [Fact]
    public async Task Type8_WithAcknowledgingHandler_IsAcknowledged()
    {
        await using var harness = await IntegrationHarness.StartAsync(
            configure: (server, _, _, _) => server.RegisterCustomPacketHandler(8, ProtocolModule.CreateAcknowledgingPacketHandler()));
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);

        await client.SendAsync(Type8());

        // Подтверждение повторяет тип, фрагмент и номер пакета.
        var ack = await client.ReceivePacketAsync();
        Assert.Equal((PrudpPacketType)8, ack.Type);
        Assert.Equal(PrudpFlags.Ack, ack.Flags);
        Assert.Equal(3, ack.FragmentId);
        Assert.Equal(0x0304, ack.PacketId);

        // Соединение продолжает работать.
        var ping = await client.CallAsync(1, TestMessages.Request(harness.Services.Settings, 7, 1));
        Assert.Equal(new ushort[] { 1 }, ping.Acks);
    }

    [Fact]
    public async Task Type8_BeforeHandshake_IsAcknowledged()
    {
        await using var harness = await IntegrationHarness.StartAsync(
            configure: (server, _, _, _) => server.RegisterCustomPacketHandler(8, new AcknowledgingPacketHandler()));
        using var client = await harness.ConnectClientAsync();

        await client.SendAsync(Type8());

        var ack = await client.ReceivePacketAsync();
        Assert.Equal((PrudpPacketType)8, ack.Type);
        Assert.Equal(PrudpFlags.Ack, ack.Flags);
    }

    [Fact]
    public async Task Type8_WithoutHandler_IsIgnored()
    {
        await using var harness = await IntegrationHarness.StartAsync();
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);

        await client.SendAsync(Type8());
        await client.SendAsync(TestPackets.Ping(0x0506));

        // Пользовательского обработчика нет: пакет типа 8 пропущен, а следующий PING подтверждён.
        var ack = await client.ReceivePacketAsync();
        Assert.Equal(PrudpPacketType.Ping, ack.Type);
        Assert.Equal(0x0506, ack.PacketId);
        Assert.Equal(1, harness.Server.ConnectionCount);
    }

    [Fact]
    public async Task Type8_WithoutNeedAck_IsNotAcknowledged()
    {
        await using var harness = await IntegrationHarness.StartAsync(
            configure: (server, _, _, _) => server.RegisterCustomPacketHandler(8, new AcknowledgingPacketHandler()));
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);
        await client.SendAsync(Type8(flags: PrudpFlags.None));
        await client.SendAsync(TestPackets.Ping(0x0506));

        var ack = await client.ReceivePacketAsync();
        Assert.Equal(PrudpPacketType.Ping, ack.Type);
    }
}
