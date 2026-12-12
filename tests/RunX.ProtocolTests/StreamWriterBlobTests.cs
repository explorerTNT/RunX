using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки записи блобов с префиксом длины и сырых байт.
/// </summary>
public class StreamWriterBlobTests
{
    [Fact]
    public void WriteBuffer_WritesLengthPrefix()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteBuffer(TestSupport.Bytes(0x0A, 0x0B));

        // 0x02, 0x00, 0x00, 0x00: длина 2 как u32; далее сами байты.
        Assert.Equal(TestSupport.Bytes(0x02, 0x00, 0x00, 0x00, 0x0A, 0x0B), writer.ToArray());
    }

    [Fact]
    public void WriteBuffer_Empty_WritesZeroLength()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteBuffer([]);

        // 0x00, 0x00, 0x00, 0x00: длина 0 как u32, тела нет.
        Assert.Equal(TestSupport.Bytes(0x00, 0x00, 0x00, 0x00), writer.ToArray());
    }

    [Fact]
    public void WriteQBuffer_WritesLengthPrefix()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteQBuffer(TestSupport.Bytes(0x0A, 0x0B));

        // 0x02, 0x00: длина 2 как u16; далее сами байты.
        Assert.Equal(TestSupport.Bytes(0x02, 0x00, 0x0A, 0x0B), writer.ToArray());
    }

    [Fact]
    public void WriteQBuffer_TooLong_Throws()
    {
        var writer = TestSupport.CreateWriter();

        // 65536 байт не помещаются в поле длины u16.
        Assert.Throws<OverflowException>(() => writer.WriteQBuffer(new byte[65536]));
    }

    [Fact]
    public void WriteQBuffer_MaxLength_IsAccepted()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteQBuffer(new byte[65535]);

        // 0xFF, 0xFF: длина 65535 как u16; далее 65535 нулевых байт.
        var bytes = writer.ToArray();
        Assert.Equal(2 + 65535, bytes.Length);
        Assert.Equal(TestSupport.Bytes(0xFF, 0xFF), bytes[..2]);
    }

    [Fact]
    public void Write_AppendsRawBytes()
    {
        var writer = TestSupport.CreateWriter();

        writer.Write(TestSupport.Bytes(0x01, 0x02));
        writer.Write(TestSupport.Bytes(0x03));

        Assert.Equal(TestSupport.Bytes(0x01, 0x02, 0x03), writer.ToArray());
    }
}
