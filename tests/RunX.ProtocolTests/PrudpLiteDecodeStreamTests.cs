using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки потока из нескольких пакетов PRUDP-Lite в одном буфере с недочитанным хвостом.
/// </summary>
public class PrudpLiteDecodeStreamTests
{
    [Fact]
    public void Decode_SeveralPacketsWithPartialTail_ReturnsPacketsAndRemainder()
    {
        byte[] first = PrudpTestData.Encode(new PrudpPacket { Type = PrudpPacketType.Ping, Flags = PrudpFlags.NeedAck, PacketId = 1 });
        byte[] second = PrudpTestData.Encode(new PrudpPacket
        {
            Type = PrudpPacketType.Data,
            Flags = PrudpFlags.Reliable,
            PacketId = 2,
            Payload = "xy"u8.ToArray(),
        });
        byte[] third = PrudpTestData.Encode(new PrudpPacket
        {
            Type = PrudpPacketType.Data,
            Flags = PrudpFlags.Reliable,
            PacketId = 3,
            Payload = "abcd"u8.ToArray(),
        });

        // Два полных пакета и первые 5 байт третьего.
        byte[] partial = third[..5];
        byte[] buffer = [.. first, .. second, .. partial];
        var result = PrudpTestData.Decode(buffer);

        Assert.Equal(2, result.Packets.Count);
        Assert.Equal((PrudpPacketType.Ping, (ushort)1), (result.Packets[0].Type, result.Packets[0].PacketId));
        Assert.Equal((PrudpPacketType.Data, (ushort)2), (result.Packets[1].Type, result.Packets[1].PacketId));
        Assert.Equal("xy"u8.ToArray(), result.Packets[1].Payload);
        Assert.Null(result.Error);

        // Недочитанный хвост возвращается целиком.
        Assert.Equal(partial, result.Remainder.ToArray());

        // Хвост вместе с остатком пакета разбирается как третий пакет.
        byte[] rest = [.. result.Remainder.ToArray(), .. third[5..]];
        var completed = PrudpTestData.Decode(rest);

        var packet = Assert.Single(completed.Packets);
        Assert.Equal((PrudpPacketType.Data, (ushort)3), (packet.Type, packet.PacketId));
        Assert.Equal("abcd"u8.ToArray(), packet.Payload);
        Assert.Equal(0, completed.Remainder.Length);
        Assert.Null(completed.Error);
    }

    [Fact]
    public void Decode_TwoPacketsBackToBack_ReturnsBoth()
    {
        byte[] buffer =
        [
            .. PrudpTestData.RawPingNeedAck(packetId: 7),
            .. PrudpTestData.RawDataReliable(packetId: 8, 0xC0, 0xC1),
        ];

        var result = PrudpTestData.Decode(buffer);

        Assert.Equal(2, result.Packets.Count);
        Assert.Equal((PrudpPacketType.Ping, (ushort)7), (result.Packets[0].Type, result.Packets[0].PacketId));
        Assert.Equal((PrudpPacketType.Data, (ushort)8), (result.Packets[1].Type, result.Packets[1].PacketId));
        Assert.Equal(TestSupport.Bytes(0xC0, 0xC1), result.Packets[1].Payload);
        Assert.Equal(0, result.Remainder.Length);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Decode_EveryPrefixOfPacketStream_ReturnsOnlyCompletePackets()
    {
        // Три пакета длиной 12, 14 и 12 байт.
        byte[] first = PrudpTestData.RawPingNeedAck(packetId: 1);
        byte[] second = PrudpTestData.RawDataReliable(packetId: 2, 0x0A, 0x0B);
        byte[] third = PrudpTestData.RawPingNeedAck(packetId: 3);
        byte[] full = [.. first, .. second, .. third];

        // Для любого префикса: полные пакеты разбираются без ошибки, остальное возвращается хвостом.
        var consumed = 0;
        var expectedPackets = 0;
        var boundaries = new[] { first.Length, first.Length + second.Length, full.Length };

        for (var length = 0; length <= full.Length; length++)
        {
            if (expectedPackets < boundaries.Length && length == boundaries[expectedPackets])
            {
                expectedPackets++;
            }

            consumed = expectedPackets == 0 ? 0 : boundaries[expectedPackets - 1];
            var result = PrudpTestData.Decode(full[..length]);

            Assert.Null(result.Error);
            Assert.Equal(expectedPackets, result.Packets.Count);
            Assert.Equal(length - consumed, result.Remainder.Length);
            Assert.Equal(full[consumed..length], result.Remainder.ToArray());
        }
    }
}
