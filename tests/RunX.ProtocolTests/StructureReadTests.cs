using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestStructures;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки чтения структур: рамка уровней, усечённые данные, лишние байты в теле уровня.
/// </summary>
public class StructureReadTests
{
    [Fact]
    public void ResultRange_RoundTrips()
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteStructure(new ResultRange { Offset = 1234, Size = 56 }));
        var range = new ResultRange();

        reader.ReadStructure(range);

        Assert.Equal(1234u, range.Offset);
        Assert.Equal(56u, range.Size);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void ReadStructure_HeadersDisabled_ReadsFlatBody()
    {
        var settings = TestSupport.CreateFlatSettings(pidSize: 8);
        var reader = TestSupport.CreateServices(settings).Streams.CreateReader(
            TestSupport.Bytes(0x01, 0x00, 0x00, 0x00, 0x02, 0x00, 0x00, 0x00),
            settings);
        var range = new ResultRange();

        reader.ReadStructure(range);

        Assert.Equal(1u, range.Offset);
        Assert.Equal(2u, range.Size);
        Assert.False(reader.HasError);
    }

    [Fact]
    public void TwoLevels_RoundTrip()
    {
        var reader = TestSupport.WriteThenRead(
            writer => writer.WriteStructure(
                new DerivedRecord { Number = 0xDEADBEEF, Name = "наследование", Owner = 0x1122334455667788, Active = true }));
        var record = new DerivedRecord();

        reader.ReadStructure(record);

        Assert.Equal(0xDEADBEEFu, record.Number);
        Assert.Equal("наследование", record.Name);
        Assert.Equal(0x1122334455667788ul, record.Owner);
        Assert.True(record.Active);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void ReadStructure_AcceptsHigherVersion()
    {
        // Версия уровня 0xFF выше ожидаемой, но принимается как есть.
        var reader = TestSupport.CreateReader(
            0xFF,
            0x08, 0x00, 0x00, 0x00,
            0x05, 0x00, 0x00, 0x00,
            0x0A, 0x00, 0x00, 0x00);
        var range = new ResultRange();

        reader.ReadStructure(range);

        Assert.Equal(5u, range.Offset);
        Assert.Equal(10u, range.Size);
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadStructure_ExtraBytesInLevelBody_AreSkipped()
    {
        // Длина тела 10, хотя полей только на 8 байт: лишние 0xEE 0xFF пропускаются по длине.
        var reader = TestSupport.CreateReader(
            0x00,
            0x0A, 0x00, 0x00, 0x00,
            0x05, 0x00, 0x00, 0x00,
            0x0A, 0x00, 0x00, 0x00,
            0xEE, 0xFF);
        var range = new ResultRange();

        reader.ReadStructure(range);

        Assert.Equal(5u, range.Offset);
        Assert.Equal(10u, range.Size);
        Assert.False(reader.HasError);
        Assert.Equal(0, reader.Remaining);
    }

    [Fact]
    public void ReadStructure_TruncatedLevelBody_ErrorReachesRootReader()
    {
        // Уровень 1 объявляет тело 4 байта, хотя его поля (u32 и строка) занимают больше:
        // вложенный поток читает Number, а на строке обрывается. Ошибка доходит до корневого
        // потока, и следующие уровни уже не читаются.
        var reader = TestSupport.CreateReader(
            0x00,
            0x04, 0x00, 0x00, 0x00,
            0x01, 0x00, 0x00, 0x00,
            0x02,
            0x09, 0x00, 0x00, 0x00,
            0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x01,
            0x7F);
        var record = new DerivedRecord();

        reader.ReadStructure(record);

        Assert.Equal(1u, record.Number);
        Assert.Equal(string.Empty, record.Name);
        Assert.True(reader.HasError);
        Assert.Contains("вложенного потока", reader.Error!.Message, StringComparison.Ordinal);

        // После ошибки чтение корня возвращает нули, второй уровень не читается.
        Assert.Equal(0ul, record.Owner);
        Assert.False(record.Active);
        Assert.Equal(0, reader.ReadU8());
    }

    [Fact]
    public void ReadStructure_TruncatedSecondLevel_AlsoReachesRootReader()
    {
        // Уровень 1 корректен (число 1 и строка «ab»), а тело уровня 2 объявлено на 1 байт,
        // хотя его поля занимают 9.
        var reader = TestSupport.CreateReader(
            0x00,
            0x09, 0x00, 0x00, 0x00,
            0x01, 0x00, 0x00, 0x00,
            0x03, 0x00, 0x61, 0x62, 0x00,
            0x02,
            0x01, 0x00, 0x00, 0x00,
            0x03);
        var record = new DerivedRecord();

        reader.ReadStructure(record);

        Assert.Equal(1u, record.Number);
        Assert.Equal("ab", record.Name);
        Assert.Equal(0ul, record.Owner);
        Assert.True(reader.HasError);
        Assert.Contains("вложенного потока", reader.Error!.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadStructure_TruncatedBody_SetsErrorOnParent()
    {
        // Длина тела 8 объявлена, но в буфере только 4 байта тела.
        var reader = TestSupport.CreateReader(0x00, 0x08, 0x00, 0x00, 0x00, 0x05, 0x00, 0x00);
        var range = new ResultRange();

        reader.ReadStructure(range);

        Assert.Equal(0u, range.Offset);
        Assert.True(reader.HasError);
    }

    [Fact]
    public void ReadStructure_TruncatedHeader_SetsErrorOnParent()
    {
        // От поля длины остался один байт.
        var reader = TestSupport.CreateReader(0x00, 0x08);
        var range = new ResultRange();

        reader.ReadStructure(range);

        Assert.True(reader.HasError);
    }

    [Fact]
    public void EmptyLevel_RoundTrips()
    {
        var reader = TestSupport.WriteThenRead(
            writer => writer.WriteStructure(new RecordWithEmptyLevel { First = 0xA1, Last = 0xB2 }));
        var record = new RecordWithEmptyLevel();

        reader.ReadStructure(record);

        Assert.Equal(0xA1, record.First);
        Assert.Equal(0xB2, record.Last);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void NestedStructure_RoundTrips()
    {
        var reader = TestSupport.WriteThenRead(
            writer => writer.WriteStructure(new WrapperRecord
            {
                Inner = new DerivedRecord { Number = 1, Name = "внутри", Owner = 2, Active = true },
                Tags = [0x0102, 0x0304],
                Flags = 0x77,
            }));
        var record = new WrapperRecord();

        reader.ReadStructure(record);

        Assert.Equal(1u, record.Inner.Number);
        Assert.Equal("внутри", record.Inner.Name);
        Assert.Equal(2ul, record.Inner.Owner);
        Assert.True(record.Inner.Active);
        Assert.Equal(new ushort[] { 0x0102, 0x0304 }, record.Tags);
        Assert.Equal(0x77, record.Flags);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void ListOfStructures_RoundTrips()
    {
        var writer = TestSupport.CreateWriter();
        ResultRange[] ranges = [new() { Offset = 1, Size = 2 }, new() { Offset = 3, Size = 4 }];

        writer.WriteList(ranges, static (output, range) => output.WriteStructure(range));

        // Ожидаемые байты: счётчик 2, затем две рамки [версия 0][длина 8][Offset][Size].
        Assert.Equal(
            TestSupport.Bytes(
                0x02, 0x00, 0x00, 0x00,
                0x00, 0x08, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x02, 0x00, 0x00, 0x00,
                0x00, 0x08, 0x00, 0x00, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00),
            writer.ToArray());

        var reader = TestSupport.Services.Streams.CreateReader(writer.Bytes, TestSupport.SwitchSettings);
        var result = reader.ReadList(
            static item =>
            {
                var range = new ResultRange();
                item.ReadStructure(range);
                return range;
            });

        Assert.Equal(2, result.Count);
        Assert.Equal(new uint[] { 1, 2 }, new[] { result[0].Offset, result[0].Size });
        Assert.Equal(new uint[] { 3, 4 }, new[] { result[1].Offset, result[1].Size });
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void ReadStructure_Null_Throws()
    {
        var reader = TestSupport.CreateReader();

        Assert.Throws<ArgumentNullException>(() => reader.ReadStructure(null!));
    }
}
