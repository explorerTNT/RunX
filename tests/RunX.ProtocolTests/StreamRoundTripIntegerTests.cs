using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Round-trip целых чисел, кодов результата, отметок времени и PID через запись и чтение.
/// </summary>
public class StreamRoundTripIntegerTests
{
    [Theory]
    [InlineData(0x00)]
    [InlineData(0x7F)]
    [InlineData(0xFF)]
    public void U8_RoundTrips(byte value)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteU8(value));

        Assert.Equal(value, reader.ReadU8());
        TestSupport.AssertConsumed(reader);
    }

    [Theory]
    [InlineData(0x0000)]
    [InlineData(0x1234)]
    [InlineData(0xFFFF)]
    public void U16_RoundTrips(int value)
    {
        var expected = (ushort)value;
        var reader = TestSupport.WriteThenRead(writer => writer.WriteU16(expected));

        Assert.Equal(expected, reader.ReadU16());
        TestSupport.AssertConsumed(reader);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(0x12345678u)]
    [InlineData(uint.MaxValue)]
    public void U32_RoundTrips(uint value)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteU32(value));

        Assert.Equal(value, reader.ReadU32());
        TestSupport.AssertConsumed(reader);
    }

    [Theory]
    [InlineData(0ul)]
    [InlineData(0x0123456789ABCDEFul)]
    [InlineData(ulong.MaxValue)]
    public void U64_RoundTrips(ulong value)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteU64(value));

        Assert.Equal(value, reader.ReadU64());
        TestSupport.AssertConsumed(reader);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(sbyte.MinValue)]
    [InlineData(sbyte.MaxValue)]
    public void S8_RoundTrips(sbyte value)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteS8(value));

        Assert.Equal(value, reader.ReadS8());
        TestSupport.AssertConsumed(reader);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(short.MinValue)]
    [InlineData(short.MaxValue)]
    public void S16_RoundTrips(short value)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteS16(value));

        Assert.Equal(value, reader.ReadS16());
        TestSupport.AssertConsumed(reader);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void S32_RoundTrips(int value)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteS32(value));

        Assert.Equal(value, reader.ReadS32());
        TestSupport.AssertConsumed(reader);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(long.MinValue)]
    [InlineData(long.MaxValue)]
    public void S64_RoundTrips(long value)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteS64(value));

        Assert.Equal(value, reader.ReadS64());
        TestSupport.AssertConsumed(reader);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(0x80010002u)]
    public void Result_RoundTrips(uint code)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteResult(code));

        Assert.Equal(code, reader.ReadResult());
        TestSupport.AssertConsumed(reader);
    }

    [Theory]
    [InlineData(0ul)]
    [InlineData(0x1122334455667788ul)]
    public void DateTime_RoundTrips(ulong value)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteDateTime(value));

        Assert.Equal(value, reader.ReadDateTime());
        TestSupport.AssertConsumed(reader);
    }

    [Theory]
    [InlineData(0ul)]
    [InlineData(0x123456789Aul)]
    [InlineData(ulong.MaxValue)]
    public void Pid_EightBytes_RoundTrips(ulong value)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WritePid(value));

        Assert.Equal(value, reader.ReadPid());
        TestSupport.AssertConsumed(reader);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(0x12345678u)]
    [InlineData(uint.MaxValue)]
    public void Pid_FourBytes_RoundTrips(uint value)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WritePid(value), TestSupport.CreateFlatSettings(pidSize: 4));

        Assert.Equal(value, reader.ReadPid());
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void Pid_FourBytes_TruncatesToLowThirtyTwoBits()
    {
        var settings = TestSupport.CreateFlatSettings(pidSize: 4);
        var writer = TestSupport.CreateWriter(settings);

        writer.WritePid(0x123456789A);

        // Записывается только младшая половина числа 0x123456789A, то есть 0x3456789A: 4 байта.
        Assert.Equal(TestSupport.Bytes(0x9A, 0x78, 0x56, 0x34), writer.ToArray());

        var reader = TestSupport.CreateServices(settings).Streams.CreateReader(writer.Bytes, settings);
        Assert.Equal(0x3456789Aul, reader.ReadPid());
        TestSupport.AssertConsumed(reader);
    }
}
