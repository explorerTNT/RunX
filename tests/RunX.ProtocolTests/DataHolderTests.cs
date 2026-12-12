using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки DataHolder («любые данные»): имя класса, поле размера, тело с префиксом длины.
/// </summary>
public class DataHolderTests
{
    [Fact]
    public void WriteAnyData_WritesNameSizeAndBufferedStructure()
    {
        var writer = TestSupport.CreateWriter();
        var holder = new DataHolder { Name = "Box", Data = new ResultRange { Offset = 5, Size = 10 } };

        writer.WriteAnyData(holder);

        // 0x04, 0x00, 0x42, 0x6F, 0x78, 0x00: имя «Box» как строка NEX (длина 4 = 3 символа и терминатор).
        // 0x11, 0x00, 0x00, 0x00: размер следующего буфера вместе с префиксом длины: тело 13 байт + 4 = 17.
        // 0x0D, 0x00, 0x00, 0x00: блоб длиной 13 байт как u32 (1 + 4 + 4 + 4).
        // Тело: рамка структуры [0x00 версия][0x08 0x00 0x00 0x00 длина][Offset = 5][Size = 10].
        Assert.Equal(
            TestSupport.Bytes(
                0x04, 0x00, 0x42, 0x6F, 0x78, 0x00,
                0x11, 0x00, 0x00, 0x00,
                0x0D, 0x00, 0x00, 0x00,
                0x00, 0x08, 0x00, 0x00, 0x00,
                0x05, 0x00, 0x00, 0x00,
                0x0A, 0x00, 0x00, 0x00),
            writer.ToArray());
    }

    [Fact]
    public void WriteAnyData_WithoutStructure_WritesEmptyBody()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteAnyData(new DataHolder { Name = "A" });

        // 0x02, 0x00, 0x41, 0x00: имя «A» как строка NEX (длина 2 = символ и терминатор).
        // 0x04, 0x00, 0x00, 0x00: размер буфера без тела равен одному префиксу длины.
        // 0x00, 0x00, 0x00, 0x00: блоб длиной 0.
        Assert.Equal(
            TestSupport.Bytes(
                0x02, 0x00, 0x41, 0x00,
                0x04, 0x00, 0x00, 0x00,
                0x00, 0x00, 0x00, 0x00),
            writer.ToArray());
    }

    [Fact]
    public void AnyData_RoundTrips_NameAndBody()
    {
        var holder = new DataHolder { Name = "Box", Data = new ResultRange { Offset = 5, Size = 10 } };
        var reader = TestSupport.WriteThenRead(writer => writer.WriteAnyData(holder));

        // Независимо сериализованная структура задаёт ожидаемое тело.
        var expectedBody = TestSupport.CreateWriter();
        expectedBody.WriteStructure(new ResultRange { Offset = 5, Size = 10 });

        var (name, body) = reader.ReadAnyData();
        var range = new ResultRange();
        TestSupport.Services.Streams.CreateReader(body, TestSupport.SwitchSettings).ReadStructure(range);

        Assert.Equal("Box", name);
        Assert.Equal(expectedBody.ToArray(), body.ToArray());
        Assert.Equal(5u, range.Offset);
        Assert.Equal(10u, range.Size);
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void ReadAnyData_SizeFieldIsNotValidated()
    {
        // 0x02, 0x00, 0x61, 0x00: имя «a»; 0x63, 0x00, 0x00, 0x00: поле размера 99 не соответствует буферу;
        // 0x01, 0x00, 0x00, 0x00: блоб длиной 1; 0x07: тело.
        var reader = TestSupport.CreateReader(
            0x02, 0x00, 0x61, 0x00, 0x63, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x07);

        // Поле размера читается и пропускается, как байт версии структуры: проверка остаётся вызывающему коду.
        var (name, body) = reader.ReadAnyData();

        Assert.Equal("a", name);
        Assert.Equal(TestSupport.Bytes(0x07), body.ToArray());
        Assert.False(reader.HasError);
    }

    [Fact]
    public void ReadAnyData_TruncatedBody_SetsError()
    {
        // Блоб объявлен длиной 4, а в буфере один байт.
        var reader = TestSupport.CreateReader(
            0x02, 0x00, 0x61, 0x00, 0x08, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0x07);

        var (name, body) = reader.ReadAnyData();

        Assert.Equal("a", name);
        Assert.Equal(0, body.Length);
        Assert.True(reader.HasError);
    }

    [Fact]
    public void WriteAnyData_Null_Throws()
    {
        var writer = TestSupport.CreateWriter();

        Assert.Throws<ArgumentNullException>(() => writer.WriteAnyData(null!));
    }
}
