using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки записи PID: 8 или 4 байта little-endian в зависимости от настроек.
/// </summary>
public class StreamWriterPidTests
{
    [Fact]
    public void WritePid_WritesEightBytesForSwitchProfile()
    {
        var writer = TestSupport.CreateWriter();

        writer.WritePid(0x123456789A);

        // В профиле Switch PID занимает 8 байт: число 0x000000123456789A от младшего байта к старшему.
        Assert.Equal(
            TestSupport.Bytes(0x9A, 0x78, 0x56, 0x34, 0x12, 0x00, 0x00, 0x00),
            writer.ToArray());
    }

    [Fact]
    public void WritePid_WritesFourBytesWhenPidSizeIsFour()
    {
        var writer = TestSupport.CreateWriter(TestSupport.CreateFlatSettings(pidSize: 4));

        writer.WritePid(0x123456789A);

        // При размере 4 байта остаётся только младшие 32 бита числа: 0x3456789A.
        Assert.Equal(TestSupport.Bytes(0x9A, 0x78, 0x56, 0x34), writer.ToArray());
    }
}
