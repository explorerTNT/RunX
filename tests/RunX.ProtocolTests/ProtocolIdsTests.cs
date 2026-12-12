using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки справочника номеров протоколов RMC.
/// </summary>
public class ProtocolIdsTests
{
    private static readonly ushort[] AllIds =
    [
        ProtocolIds.NatTraversal,
        ProtocolIds.TicketGranting,
        ProtocolIds.SecureConnection,
        ProtocolIds.Notifications,
        ProtocolIds.MatchMaking,
        ProtocolIds.MatchMakingExt,
        ProtocolIds.MatchmakeExtension,
        ProtocolIds.Utility,
        ProtocolIds.Ranking,
    ];

    [Fact]
    public void Values_MatchSpecifiedNumbers()
    {
        // Значения заданы самим справочником; тест фиксирует их, чтобы случайное изменение
        // не прошло незамеченным.
        Assert.Equal(0x03, ProtocolIds.NatTraversal);
        Assert.Equal(0x0A, ProtocolIds.TicketGranting);
        Assert.Equal(0x0B, ProtocolIds.SecureConnection);
        Assert.Equal(0x0E, ProtocolIds.Notifications);
        Assert.Equal(0x15, ProtocolIds.MatchMaking);
        Assert.Equal(0x32, ProtocolIds.MatchMakingExt);
        Assert.Equal(0x6D, ProtocolIds.MatchmakeExtension);
        Assert.Equal(0x6E, ProtocolIds.Utility);
        Assert.Equal(0x70, ProtocolIds.Ranking);
    }

    [Fact]
    public void Ids_AreDistinct()
    {
        Assert.Equal(AllIds.Length, AllIds.Distinct().Count());
    }

    [Fact]
    public void AllIds_FitPlainProtocolByte()
    {
        foreach (var id in AllIds)
        {
            // Все номера справочника не превышают 0x7E и кодируются одним байтом
            // без escape-кода 0x7F.
            Assert.InRange(id, 0, 0x7E);
        }
    }

    [Fact]
    public void DirectoryIds_UsableInRmcMessages()
    {
        var services = TestSupport.Services;

        foreach (var id in AllIds)
        {
            var message = RmcMessage.CreateRequest(services.Settings, id, 1, 1, ReadOnlyMemory<byte>.Empty);

            var parsed = services.RmcDecoder.Parse(services.Settings, services.RmcEncoder.Encode(message));

            Assert.Equal(id, parsed.Message!.Protocol);
        }
    }
}
