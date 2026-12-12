using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки чтения PID: 8 или 4 байта в зависимости от настроек.
/// </summary>
public class StreamReaderPidTests
{
    [Fact]
    public void ReadPid_ReadsEightBytesForSwitchProfile()
    {
        var reader = TestSupport.CreateReader(0x9A, 0x78, 0x56, 0x34, 0x12, 0x00, 0x00, 0x00);

        // 0x000000123456789A от младшего байта к старшему.
        Assert.Equal(0x123456789Aul, reader.ReadPid());
        Assert.Equal(0, reader.Remaining);
    }

    [Fact]
    public void ReadPid_ReadsFourBytesWhenPidSizeIsFour()
    {
        var settings = TestSupport.CreateFlatSettings(pidSize: 4);
        var reader = TestSupport.CreateServices(settings).Streams.CreateReader(
            TestSupport.Bytes(0x9A, 0x78, 0x56, 0x34, 0xFF),
            settings);

        // При размере 4 байта читается только u32 0x3456789A, следующий байт остаётся в потоке.
        Assert.Equal(0x3456789Aul, reader.ReadPid());
        Assert.Equal(1, reader.Remaining);
    }
}
