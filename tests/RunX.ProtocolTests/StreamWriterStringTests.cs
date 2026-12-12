using System.Text;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки записи строк NEX и адреса станции: длина в байтах UTF-8 как u16
/// с учётом завершающего нуля, затем байты UTF-8 и 0x00.
/// </summary>
public class StreamWriterStringTests
{
    [Fact]
    public void WriteString_WritesLengthUtf8AndTerminator()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteString("runx");

        // 0x05, 0x00: длина 5 как u16 = 4 символа ASCII + завершающий нулевой байт.
        // 0x72 'r', 0x75 'u', 0x6E 'n', 0x78 'x': байты UTF-8 (для ASCII совпадают с кодами).
        // 0x00: завершающий нулевой байт.
        Assert.Equal(
            TestSupport.Bytes(0x05, 0x00, 0x72, 0x75, 0x6E, 0x78, 0x00),
            writer.ToArray());
    }

    [Fact]
    public void WriteString_Empty_WritesOnlyTerminator()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteString(string.Empty);

        // 0x01, 0x00: длина 1 (только терминатор); 0x00: сам терминатор.
        Assert.Equal(TestSupport.Bytes(0x01, 0x00, 0x00), writer.ToArray());
    }

    [Fact]
    public void WriteString_EncodesUtf8()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteString("жя");

        // 0x05, 0x00: длина 5 = 2 байта на каждую из двух кириллических букв + терминатор.
        // 0xD0 0xB6: буква «ж» (U+0436) в UTF-8; 0xD1 0x8F: буква «я» (U+044F).
        // 0x00: терминатор.
        Assert.Equal(
            TestSupport.Bytes(0x05, 0x00, 0xD0, 0xB6, 0xD1, 0x8F, 0x00),
            writer.ToArray());
    }

    [Fact]
    public void WriteString_MaxLength_IsAccepted()
    {
        var writer = TestSupport.CreateWriter();

        // 65534 однобайтовых символа + терминатор = 65535, максимум поля u16.
        writer.WriteString(new string('a', 65534));

        var bytes = writer.ToArray();
        Assert.Equal(2 + 65535, bytes.Length);
        Assert.Equal(0xFF, bytes[0]); // младший байт длины 65535
        Assert.Equal(0xFF, bytes[1]); // старший байт длины 65535
        Assert.Equal(0x00, bytes[^1]);
    }

    [Fact]
    public void WriteString_TooLong_Throws()
    {
        var writer = TestSupport.CreateWriter();

        // 65535 символов + терминатор = 65536, в поле u16 не помещается.
        Assert.Throws<OverflowException>(() => writer.WriteString(new string('a', 65535)));
    }

    [Fact]
    public void WriteString_Null_Throws()
    {
        var writer = TestSupport.CreateWriter();

        Assert.Throws<ArgumentNullException>(() => writer.WriteString(null!));
    }

    [Fact]
    public void WriteStationUrl_WritesUrlAsString()
    {
        var writer = TestSupport.CreateWriter();
        var url = new StationUrl("prudp");
        url.Set("address", "192.0.2.10");

        writer.WriteStationUrl(url);

        // Строка «prudp:/address=192.0.2.10» содержит 25 символов ASCII,
        // вместе с терминатором получается 26 = 0x1A.
        var bytes = writer.ToArray();
        Assert.Equal(2 + 26, bytes.Length);
        Assert.Equal(TestSupport.Bytes(0x1A, 0x00), bytes[..2]);
        Assert.Equal(Encoding.ASCII.GetBytes("prudp:/address=192.0.2.10"), bytes[2..^1]);
        Assert.Equal(0x00, bytes[^1]);
    }

    [Fact]
    public void WriteStationUrl_Null_Throws()
    {
        var writer = TestSupport.CreateWriter();

        Assert.Throws<ArgumentNullException>(() => writer.WriteStationUrl(null!));
    }
}
