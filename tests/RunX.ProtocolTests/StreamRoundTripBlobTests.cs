using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Round-trip блобов с префиксом длины u32 и u16.
/// </summary>
public class StreamRoundTripBlobTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    public void Buffer_RoundTrips(int length)
    {
        var value = Enumerable.Range(0, length).Select(i => (byte)(i * 17)).ToArray();
        var reader = TestSupport.WriteThenRead(writer => writer.WriteBuffer(value));

        Assert.Equal(value, reader.ReadBuffer().ToArray());
        TestSupport.AssertConsumed(reader);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    public void QBuffer_RoundTrips(int length)
    {
        var value = Enumerable.Range(0, length).Select(i => (byte)(i * 17)).ToArray();
        var reader = TestSupport.WriteThenRead(writer => writer.WriteQBuffer(value));

        Assert.Equal(value, reader.ReadQBuffer().ToArray());
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void RawBytes_RoundTripThroughReadAll()
    {
        var value = new byte[300];
        for (var i = 0; i < value.Length; i++)
        {
            value[i] = (byte)i;
        }

        var reader = TestSupport.WriteThenRead(writer => writer.Write(value));

        Assert.Equal(value, reader.ReadAll().ToArray());
        TestSupport.AssertConsumed(reader);
    }
}
