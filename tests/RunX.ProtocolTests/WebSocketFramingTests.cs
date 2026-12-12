using System.Net.Sockets;
using System.Security.Authentication;
using RunX.Protocol.Adapters;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки чтения и записи кадров WebSocket над потоком в памяти: маскирование,
/// фрагментация, контрольные кадры и ответы на нарушения протокола.
/// </summary>
public class WebSocketFramingTests
{
    private static readonly byte[] Mask = [0x01, 0x02, 0x03, 0x04];

    private static readonly byte[] ProtocolErrorClose = [0x88, 0x02, 0x03, 0xEA];

    [Fact]
    public async Task Reader_MaskedBinaryFrame_ReturnsUnmaskedPayload()
    {
        var result = await ReadAllAsync(MaskedFrame(0x82, [1, 2, 3]));

        Assert.Equal(new byte[] { 1, 2, 3 }, result.Payload);
        Assert.Empty(result.Output);

        // Конец потока равнозначен закрытию транспорта.
        Assert.Equal(1, result.Closes);
    }

    [Fact]
    public async Task Reader_ReturnsOnlyWhatFitsInBuffer()
    {
        var result = await ReadAllAsync(MaskedFrame(0x82, [1, 2, 3, 4, 5]), bufferSize: 2);

        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, result.Payload);
        Assert.Equal(new[] { 2, 2, 1, 0 }, result.Reads);
    }

    [Fact]
    public async Task Reader_SixteenBitLength_IsReadFully()
    {
        var payload = Enumerable.Range(0, 300).Select(value => (byte)value).ToArray();
        var frame = new byte[4 + Mask.Length + payload.Length];
        frame[0] = 0x82;
        frame[1] = 0x80 | 126;
        frame[2] = 0x01;
        frame[3] = 0x2C;
        Mask.CopyTo(frame, 4);
        for (var index = 0; index < payload.Length; index++)
        {
            frame[4 + Mask.Length + index] = (byte)(payload[index] ^ Mask[index & 3]);
        }

        var result = await ReadAllAsync(frame, bufferSize: 100);

        Assert.Equal(payload, result.Payload);
    }

    [Fact]
    public async Task Reader_UnmaskedFrame_ClosesWithProtocolError()
    {
        var result = await ReadAllAsync([0x82, 0x01, 0x00]);

        Assert.Empty(result.Payload);
        Assert.Equal(ProtocolErrorClose, result.Output);
        Assert.Equal(1, result.Closes);
    }

    [Fact]
    public async Task Reader_ReservedBitSet_ClosesWithProtocolError()
    {
        var result = await ReadAllAsync([0xC2, 0x80, 0x01, 0x02, 0x03, 0x04]);

        Assert.Equal(ProtocolErrorClose, result.Output);
        Assert.Equal(1, result.Closes);
    }

    [Fact]
    public async Task Reader_UnknownDataOpcode_ClosesWithProtocolError()
    {
        var result = await ReadAllAsync(MaskedFrame(0x83, [1]));

        Assert.Equal(ProtocolErrorClose, result.Output);
        Assert.Equal(1, result.Closes);
    }

    [Fact]
    public async Task Reader_ControlFrameTooLong_ClosesWithProtocolError()
    {
        var result = await ReadAllAsync([0x89, 0xFE, 0x00, 0x7E, 0x00, 0x00, 0x00, 0x00]);

        Assert.Equal(ProtocolErrorClose, result.Output);
        Assert.Equal(1, result.Closes);
    }

    [Fact]
    public async Task Reader_Ping_IsAnsweredWithPong()
    {
        var result = await ReadAllAsync([.. MaskedFrame(0x89, [0xFF]), .. MaskedFrame(0x82, [7])]);

        Assert.Equal(new byte[] { 7 }, result.Payload);
        Assert.Equal(new byte[] { 0x8A, 0x01, 0xFF }, result.Output);
    }

    [Fact]
    public async Task Reader_Pong_IsIgnored()
    {
        var result = await ReadAllAsync([.. MaskedFrame(0x8A, [1]), .. MaskedFrame(0x82, [9])]);

        Assert.Equal(new byte[] { 9 }, result.Payload);
        Assert.Empty(result.Output);
    }

    [Fact]
    public async Task Reader_TextMessage_IsSkipped()
    {
        var result = await ReadAllAsync([.. MaskedFrame(0x81, "a"u8.ToArray()), .. MaskedFrame(0x82, "b"u8.ToArray())]);

        Assert.Equal("b"u8.ToArray(), result.Payload);
        Assert.Empty(result.Output);
    }

    [Fact]
    public async Task Reader_FragmentedMessage_IsDeliveredInParts()
    {
        var result = await ReadAllAsync(
        [
            .. MaskedFrame(0x02, "ab"u8.ToArray()),
            .. MaskedFrame(0x00, "cd"u8.ToArray()),
            .. MaskedFrame(0x80, "ef"u8.ToArray()),
        ]);

        Assert.Equal("abcdef"u8.ToArray(), result.Payload);
        Assert.Equal(new[] { 2, 2, 2, 0 }, result.Reads);
    }

    [Fact]
    public async Task Reader_NewDataFrameInsideFragmentedMessage_ClosesWithProtocolError()
    {
        var result = await ReadAllAsync([.. MaskedFrame(0x02, "ab"u8.ToArray()), .. MaskedFrame(0x82, "x"u8.ToArray())]);

        Assert.Equal("ab"u8.ToArray(), result.Payload);
        Assert.Equal(ProtocolErrorClose, result.Output);
        Assert.Equal(1, result.Closes);
    }

    [Fact]
    public async Task Reader_ContinuationWithoutMessage_ClosesWithProtocolError()
    {
        var result = await ReadAllAsync(MaskedFrame(0x80, "x"u8.ToArray()));

        Assert.Equal(ProtocolErrorClose, result.Output);
        Assert.Equal(1, result.Closes);
    }

    [Fact]
    public async Task Reader_CloseFrame_IsAnsweredWithSameCodeAndCloses()
    {
        var result = await ReadAllAsync(MaskedFrame(0x88, [0x03, 0xE8]));

        Assert.Equal(new byte[] { 0x88, 0x02, 0x03, 0xE8 }, result.Output);
        Assert.Equal(1, result.Closes);
    }

    [Fact]
    public async Task Reader_EmptyCloseFrame_IsAnsweredWithEmptyCloseFrame()
    {
        var result = await ReadAllAsync([0x88, 0x80, .. Mask]);

        Assert.Equal(new byte[] { 0x88, 0x00 }, result.Output);
        Assert.Equal(1, result.Closes);
    }

    [Fact]
    public async Task Writer_SendAsync_WritesUnmaskedBinaryFrame()
    {
        using var output = new MemoryStream();
        var writer = new WebSocketFrameWriter(output, TimeSpan.FromSeconds(5));

        await writer.SendAsync(WebSocketFrame.BinaryOpcode, new byte[] { 1, 2 }, CancellationToken.None);

        Assert.Equal(new byte[] { 0x82, 0x02, 0x01, 0x02 }, output.ToArray());
    }

    [Fact]
    public async Task Writer_TrySendWithoutWaitingAsync_ReturnsFalseWhileWriteIsPending()
    {
        using var stream = new StallingStream();
        var writer = new WebSocketFrameWriter(stream, TimeSpan.FromSeconds(5));
        var pending = writer.SendAsync(WebSocketFrame.BinaryOpcode, new byte[] { 1 }, CancellationToken.None);
        bool sentWhilePending;

        try
        {
            sentWhilePending = await writer.TrySendWithoutWaitingAsync(WebSocketFrame.CloseOpcode, new byte[] { 1 });
        }
        finally
        {
            stream.Release();
            await pending;
        }

        Assert.False(sentWhilePending);
        Assert.True(await writer.TrySendWithoutWaitingAsync(WebSocketFrame.CloseOpcode, new byte[] { 1 }));
    }

    [Fact]
    public void IsTransportFailure_RecognizesBrokenTransport()
    {
        Assert.True(WebSocketFrameWriter.IsTransportFailure(new IOException("обрыв")));
        Assert.True(WebSocketFrameWriter.IsTransportFailure(new SocketException()));
        Assert.True(WebSocketFrameWriter.IsTransportFailure(new ObjectDisposedException("поток")));
        Assert.True(WebSocketFrameWriter.IsTransportFailure(new AuthenticationException()));
        Assert.True(WebSocketFrameWriter.IsTransportFailure(new OperationCanceledException()));
        Assert.False(WebSocketFrameWriter.IsTransportFailure(new InvalidOperationException()));
    }

    // Читает поток до конца и возвращает полученную полезную нагрузку, ответы сервера и число закрытий.
    private static async Task<(byte[] Payload, byte[] Output, int Closes, int[] Reads)> ReadAllAsync(
        byte[] input,
        int bufferSize = 1024)
    {
        var output = new MemoryStream();
        var writer = new WebSocketFrameWriter(output, TimeSpan.FromSeconds(5));
        var closes = 0;
        var reader = new WebSocketFrameReader(new MemoryStream(input), writer, () => closes++);
        var buffer = new byte[bufferSize];
        var payload = new List<byte>();
        var reads = new List<int>();
        int read;

        do
        {
            read = await reader.ReadAsync(buffer, CancellationToken.None);
            reads.Add(read);
            payload.AddRange(buffer[..read]);
        }
        while (read > 0);

        return (payload.ToArray(), output.ToArray(), closes, reads.ToArray());
    }

    // Собирает маскированный кадр клиента с короткой длиной полезной нагрузки.
    private static byte[] MaskedFrame(byte first, byte[] payload)
    {
        var frame = new byte[2 + Mask.Length + payload.Length];
        frame[0] = first;
        frame[1] = (byte)(0x80 | payload.Length);
        Mask.CopyTo(frame, 2);
        for (var index = 0; index < payload.Length; index++)
        {
            frame[2 + Mask.Length + index] = (byte)(payload[index] ^ Mask[index & 3]);
        }

        return frame;
    }
}
