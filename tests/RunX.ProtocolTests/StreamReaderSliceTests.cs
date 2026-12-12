using RunX.Protocol.Adapters;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки чтения произвольных срезов байт и всего остатка.
/// </summary>
public class StreamReaderSliceTests
{
    [Fact]
    public void ReadBytes_ReturnsRequestedSlice()
    {
        var reader = TestSupport.CreateReader(0x0A, 0x0B, 0x0C);

        Assert.Equal(TestSupport.Bytes(0x0A, 0x0B), reader.ReadBytes(2).ToArray());
        Assert.Equal(1, reader.Remaining);
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadAll_ReturnsRemainingBytes()
    {
        var reader = TestSupport.CreateReader(0x0A, 0x0B, 0x0C);

        reader.ReadU8();

        // После первого байта остаются 0x0B и 0x0C.
        Assert.Equal(TestSupport.Bytes(0x0B, 0x0C), reader.ReadAll().ToArray());
        Assert.Equal(0, reader.Remaining);
    }

    [Fact]
    public void ReadAll_AtEnd_ReturnsEmptyWithoutError()
    {
        var reader = TestSupport.CreateReader();

        // В конце данных ничего нет, это не ошибка.
        Assert.Equal(0, reader.ReadAll().Length);
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadBytes_ZeroCount_NoError()
    {
        var reader = TestSupport.CreateReader(0x01);

        // Нулевая длина не читает и не считается ошибкой.
        Assert.Equal(0, reader.ReadBytes(0).Length);
        Assert.False(reader.HasError);
        Assert.Equal(1, reader.Remaining);
    }

    [Fact]
    public void Settings_AreTheOnesPassedToFactory()
    {
        var settings = TestSupport.CreateFlatSettings(pidSize: 4);
        var reader = TestSupport.CreateServices(settings).Streams.CreateReader(ReadOnlyMemory<byte>.Empty, settings);

        Assert.Same(settings, reader.Settings);
    }

    [Fact]
    public void Constructor_NullSettings_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new BinaryStreamReader(ReadOnlyMemory<byte>.Empty, null!));
    }
}
