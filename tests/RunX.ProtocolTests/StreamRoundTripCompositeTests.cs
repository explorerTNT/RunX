using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Round-trip смешанной последовательности значений разных типов в одном потоке.
/// </summary>
public class StreamRoundTripCompositeTests
{
    [Fact]
    public void MixedSequence_RoundTrips()
    {
        // Последовательность значений разных типов записывается и читается в одном порядке.
        var reader = TestSupport.WriteThenRead(
            writer =>
            {
                writer.WriteU8(0x2A);
                writer.WriteS16(-7);
                writer.WriteU32(0x12345678);
                writer.WriteU64(ulong.MaxValue);
                writer.WriteFloat(1.5f);
                writer.WriteDouble(-2.75);
                writer.WriteBool(true);
                writer.WritePid(0x123456789A);
                writer.WriteString("смесь");
                writer.WriteQBuffer(TestSupport.Bytes(0x01, 0x02));
                writer.WriteBuffer(TestSupport.Bytes(0x03));
                writer.WriteResult(0x80010002);
                writer.WriteDateTime(0x1122334455667788);
            });

        Assert.Equal(0x2A, reader.ReadU8());
        Assert.Equal(-7, reader.ReadS16());
        Assert.Equal(0x12345678u, reader.ReadU32());
        Assert.Equal(ulong.MaxValue, reader.ReadU64());
        Assert.Equal(1.5f, reader.ReadFloat());
        Assert.Equal(-2.75, reader.ReadDouble());
        Assert.True(reader.ReadBool());
        Assert.Equal(0x123456789Aul, reader.ReadPid());
        Assert.Equal("смесь", reader.ReadString());
        Assert.Equal(TestSupport.Bytes(0x01, 0x02), reader.ReadQBuffer().ToArray());
        Assert.Equal(TestSupport.Bytes(0x03), reader.ReadBuffer().ToArray());
        Assert.Equal(0x80010002u, reader.ReadResult());
        Assert.Equal(0x1122334455667788ul, reader.ReadDateTime());
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void TruncatedMixedSequence_ReportsSingleErrorAtEnd()
    {
        var complete = TestSupport.CreateWriter();
        complete.WriteString("abc");
        complete.WriteU32(7);
        complete.WriteU64(9);

        // От последовательности оставлены только 6 байтов строки: целые числа обрезаны полностью.
        var cut = complete.ToArray()[..6];
        var reader = TestSupport.CreateReader(cut);

        Assert.Equal("abc", reader.ReadString());
        Assert.Equal(0u, reader.ReadU32());
        Assert.Equal(0ul, reader.ReadU64());

        // Ошибка проверяется один раз в конце.
        Assert.True(reader.HasError);
    }
}
