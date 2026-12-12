using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.Protocol.Adapters;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки доступа к записанным байтам и защитных проверок писателя.
/// </summary>
public class StreamWriterBufferTests
{
    [Fact]
    public void Bytes_TrackWrittenBytes()
    {
        var writer = TestSupport.CreateWriter();

        Assert.Equal(0, writer.Bytes.Length);
        writer.WriteU8(0x01);
        writer.WriteU8(0x02);

        Assert.Equal(2, writer.Bytes.Length);
        Assert.Equal(TestSupport.Bytes(0x01, 0x02), writer.Bytes.ToArray());
    }

    [Fact]
    public void ToArray_ReturnsIndependentCopy()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteU8(0x01);
        var copy = writer.ToArray();
        writer.WriteU8(0x02);

        // Копия не меняется от последующей записи.
        Assert.Equal(TestSupport.Bytes(0x01), copy);
    }

    [Fact]
    public void Settings_AreTheOnesPassedToFactory()
    {
        var settings = TestSupport.CreateFlatSettings(pidSize: 4);
        var writer = TestSupport.CreateWriter(settings);

        Assert.Same(settings, writer.Settings);
    }

    [Fact]
    public void Constructor_NullSettings_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new BinaryStreamWriter(null!));
    }
}
