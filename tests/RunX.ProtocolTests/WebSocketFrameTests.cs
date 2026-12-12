using RunX.Protocol.Adapters;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки кадра WebSocket: заголовок кадров сервера, снятие маски и контрольные кадры.
/// </summary>
public class WebSocketFrameTests
{
    [Fact]
    public void WriteHeader_ShortPayload_TakesTwoBytes()
    {
        var header = new byte[WebSocketFrame.MaxHeaderSize];

        var size = WebSocketFrame.WriteHeader(header, WebSocketFrame.BinaryOpcode, 5);

        Assert.Equal(2, size);
        Assert.Equal(new byte[] { 0x82, 0x05 }, header[..2]);
    }

    [Fact]
    public void WriteHeader_MediumPayload_TakesFourBytes()
    {
        var header = new byte[WebSocketFrame.MaxHeaderSize];

        var size = WebSocketFrame.WriteHeader(header, WebSocketFrame.BinaryOpcode, 300);

        Assert.Equal(4, size);
        Assert.Equal(new byte[] { 0x82, 126, 0x01, 0x2C }, header[..4]);
    }

    [Fact]
    public void WriteHeader_LongPayload_TakesTenBytes()
    {
        var header = new byte[WebSocketFrame.MaxHeaderSize];

        var size = WebSocketFrame.WriteHeader(header, WebSocketFrame.BinaryOpcode, 70000);

        Assert.Equal(10, size);
        Assert.Equal(new byte[] { 0x82, 127, 0, 0, 0, 0, 0, 1, 0x11, 0x70 }, header);
    }

    [Fact]
    public void WriteHeader_SetsFinAndLeavesMaskBitClear()
    {
        var header = new byte[WebSocketFrame.MaxHeaderSize];

        WebSocketFrame.WriteHeader(header, WebSocketFrame.PongOpcode, 125);

        // 0x80: FIN; 0x0A: PONG; бит маски в старшем бите длины сброшен.
        Assert.Equal(0x8A, header[0]);
        Assert.Equal(125, header[1]);
    }

    [Fact]
    public void ApplyMask_RemovesMaskStartingAtOffset()
    {
        byte[] payload = [1, 2, 3, 4, 5];
        byte[] mask = [0x01, 0x02, 0x03, 0x04];

        WebSocketFrame.ApplyMask(payload, mask, 2);

        Assert.Equal(new byte[] { 1 ^ 3, 2 ^ 4, 3 ^ 1, 4 ^ 2, 5 ^ 3 }, payload);
    }

    [Fact]
    public void ApplyMask_IsItsOwnInverse()
    {
        byte[] payload = [10, 20, 30, 40, 50, 60, 70];
        byte[] mask = [0x11, 0x22, 0x33, 0x44];
        var original = (byte[])payload.Clone();

        WebSocketFrame.ApplyMask(payload, mask, 1);
        WebSocketFrame.ApplyMask(payload, mask, 1);

        Assert.Equal(original, payload);
    }

    [Fact]
    public void IsControl_DistinguishesControlFrames()
    {
        Assert.False(WebSocketFrame.IsControl(WebSocketFrame.ContinuationOpcode));
        Assert.False(WebSocketFrame.IsControl(WebSocketFrame.BinaryOpcode));
        Assert.True(WebSocketFrame.IsControl(WebSocketFrame.CloseOpcode));
        Assert.True(WebSocketFrame.IsControl(WebSocketFrame.PingOpcode));
        Assert.True(WebSocketFrame.IsControl(WebSocketFrame.PongOpcode));
    }

    [Fact]
    public void ClosePayloads_CarryTheirCodes()
    {
        Assert.Equal(new byte[] { 0x03, 0xE8 }, WebSocketFrame.CloseNormalPayload.ToArray());
        Assert.Equal(new byte[] { 0x03, 0xEA }, WebSocketFrame.ProtocolErrorClosePayload.ToArray());
    }
}
