using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestStructures;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки записи структур. При включённых заголовках каждый уровень на линии
/// обрамляется как [u8 версия][u32 длина][тело]; ожидаемые байты выведены из этой рамки.
/// </summary>
public class StructureWriteTests
{
    [Fact]
    public void WriteStructure_WritesHeaderVersionLengthAndBody()
    {
        var writer = TestSupport.CreateWriter();
        var range = new ResultRange { Offset = 5, Size = 10 };

        writer.WriteStructure(range);

        // 0x00: версия уровня 0.
        // 0x08, 0x00, 0x00, 0x00: длина тела 8 байт как u32 (два поля u32).
        // 0x05, 0x00, 0x00, 0x00: Offset = 5.
        // 0x0A, 0x00, 0x00, 0x00: Size = 10.
        Assert.Equal(
            TestSupport.Bytes(
                0x00,
                0x08, 0x00, 0x00, 0x00,
                0x05, 0x00, 0x00, 0x00,
                0x0A, 0x00, 0x00, 0x00),
            writer.ToArray());
    }

    [Fact]
    public void WriteStructure_HeadersDisabled_WritesFlatBody()
    {
        var settings = TestSupport.CreateFlatSettings(pidSize: 8);
        var writer = TestSupport.CreateWriter(settings);

        writer.WriteStructure(new ResultRange { Offset = 1, Size = 2 });

        // Без заголовков пишутся только поля: Offset = 1, Size = 2, оба u32.
        Assert.Equal(
            TestSupport.Bytes(0x01, 0x00, 0x00, 0x00, 0x02, 0x00, 0x00, 0x00),
            writer.ToArray());
    }

    [Fact]
    public void WriteStructure_TwoLevels_WritesFramePerLevel()
    {
        var writer = TestSupport.CreateWriter();
        var record = new DerivedRecord { Number = 7, Name = "ab", Owner = 3, Active = true };

        writer.WriteStructure(record);

        // Уровень 1 (базовый, версия 0):
        //   0x00: версия; 0x09, 0x00, 0x00, 0x00: длина тела 9 (u32 и строка из 5 байт).
        //   0x07, 0x00, 0x00, 0x00: Number = 7.
        //   0x03, 0x00, 0x61, 0x62, 0x00: Name = «ab»: длина 3, символы, терминатор.
        // Уровень 2 (производный, версия 2):
        //   0x02: версия; 0x09, 0x00, 0x00, 0x00: длина тела 9 (PID 8 байт и bool 1 байт).
        //   0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00: Owner = 3 как PID.
        //   0x01: Active = true.
        Assert.Equal(
            TestSupport.Bytes(
                0x00,
                0x09, 0x00, 0x00, 0x00,
                0x07, 0x00, 0x00, 0x00,
                0x03, 0x00, 0x61, 0x62, 0x00,
                0x02,
                0x09, 0x00, 0x00, 0x00,
                0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                0x01),
            writer.ToArray());
    }

    [Fact]
    public void WriteStructure_TwoLevels_HeadersDisabled_WritesBothLevelsFlat()
    {
        var settings = TestSupport.CreateFlatSettings(pidSize: 8);
        var writer = TestSupport.CreateWriter(settings);

        writer.WriteStructure(new DerivedRecord { Number = 7, Name = "ab", Owner = 3, Active = true });

        // Поля базового уровня, затем поля производного, без версий и длин.
        Assert.Equal(
            TestSupport.Bytes(
                0x07, 0x00, 0x00, 0x00,
                0x03, 0x00, 0x61, 0x62, 0x00,
                0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                0x01),
            writer.ToArray());
    }

    [Fact]
    public void EmptyLevel_IsWrittenAsEmptyBody()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteStructure(new RecordWithEmptyLevel { First = 0xA1, Last = 0xB2 });

        // 0x00: версия 0; 0x01, 0x00, 0x00, 0x00: тело 1 байт; 0xA1: First.
        // 0x09: версия 9; 0x00, 0x00, 0x00, 0x00: тело 0 байт (нет ни записи, ни чтения).
        // 0x03: версия 3; 0x01, 0x00, 0x00, 0x00: тело 1 байт; 0xB2: Last.
        Assert.Equal(
            TestSupport.Bytes(
                0x00, 0x01, 0x00, 0x00, 0x00, 0xA1,
                0x09, 0x00, 0x00, 0x00, 0x00,
                0x03, 0x01, 0x00, 0x00, 0x00, 0xB2),
            writer.ToArray());
    }

    [Fact]
    public void EmptyLevel_HeadersDisabled_WritesOnlyFields()
    {
        var settings = TestSupport.CreateFlatSettings(pidSize: 8);
        var writer = TestSupport.CreateWriter(settings);

        writer.WriteStructure(new RecordWithEmptyLevel { First = 0xA1, Last = 0xB2 });

        // Пустой уровень без заголовков не пишет ничего.
        Assert.Equal(TestSupport.Bytes(0xA1, 0xB2), writer.ToArray());
    }

    [Fact]
    public void WriteStructure_Null_Throws()
    {
        var writer = TestSupport.CreateWriter();

        Assert.Throws<ArgumentNullException>(() => writer.WriteStructure(null!));
    }
}
