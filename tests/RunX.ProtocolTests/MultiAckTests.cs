using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки разбора сводного подтверждения MULTI-ACK.
/// </summary>
public class MultiAckTests
{
    [Fact]
    public void Parse_HeaderOnly_ReturnsBaseWithoutExtras()
    {
        var multiAck = MultiAck.Parse(new byte[] { 1, 0, 0x34, 0x12 });

        Assert.Equal(0x1234, multiAck!.Value.BaseSequence);
        Assert.Empty(multiAck.Value.ExtraSequences);
    }

    [Fact]
    public void Parse_WithExtras_ReturnsAllExtras()
    {
        var multiAck = MultiAck.Parse(new byte[] { 1, 2, 1, 0, 5, 0, 7, 0 });

        Assert.Equal(1, multiAck!.Value.BaseSequence);
        Assert.Equal(new ushort[] { 5, 7 }, multiAck.Value.ExtraSequences);
    }

    [Fact]
    public void Parse_ShorterThanHeader_ReturnsNull()
    {
        Assert.Null(MultiAck.Parse(new byte[] { 1, 0, 0 }));
    }

    [Fact]
    public void Parse_CountGreaterThanPayload_ReturnsExtrasThatFit()
    {
        var multiAck = MultiAck.Parse(new byte[] { 1, 3, 1, 0, 5, 0 });

        Assert.Equal(new ushort[] { 5 }, multiAck!.Value.ExtraSequences);
    }
}
