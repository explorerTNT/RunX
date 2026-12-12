using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки отметки времени NEX: битового поля u64.
/// </summary>
public class NexDateTimeTests
{
    // Раскладка от младших битов: секунды (6 бит), минуты (6 бит), часы (5 бит),
    // день (5 бит), месяц (4 бита), год (38 бит).
    //
    // 58 = 0b111010, 59 = 0b111011, 23 = 0b10111, 31 = 0b11111, 12 = 0b1100, 2026 = 0b11111101010.
    // Склейка: 11111101010 1100 11111 10111 111011 111010 = 0x1FAB3F7EFA.
    private const ulong Packed2026_12_31_23_59_58 = 0x1FAB3F7EFAul;

    [Fact]
    public void FromCalendar_PacksBitFields()
    {
        var value = NexDateTime.FromCalendar(2026, 12, 31, 23, 59, 58);

        Assert.Equal(Packed2026_12_31_23_59_58, value.Value);
    }

    [Fact]
    public void Fields_UnpackBitfield()
    {
        var value = new NexDateTime(Packed2026_12_31_23_59_58);

        Assert.Equal(58, value.Second);
        Assert.Equal(59, value.Minute);
        Assert.Equal(23, value.Hour);
        Assert.Equal(31, value.Day);
        Assert.Equal(12, value.Month);
        Assert.Equal(2026, value.Year);
    }

    [Fact]
    public void FromCalendar_RoundTripsThroughFields()
    {
        var value = NexDateTime.FromCalendar(2035, 1, 2, 3, 4, 5);

        Assert.Equal(
            value,
            NexDateTime.FromCalendar(
                value.Year, value.Month, value.Day, value.Hour, value.Minute, value.Second));
    }

    [Fact]
    public void EachField_OccupiesItsOwnBits()
    {
        // Каждое поле по очереди равно единице: в упакованном значении оказывается один бит на его месте.
        Assert.Equal(1ul << 0, NexDateTime.FromCalendar(0, 0, 0, 0, 0, 1).Value); // секунды
        Assert.Equal(1ul << 6, NexDateTime.FromCalendar(0, 0, 0, 0, 1, 0).Value); // минуты
        Assert.Equal(1ul << 12, NexDateTime.FromCalendar(0, 0, 0, 1, 0, 0).Value); // часы
        Assert.Equal(1ul << 17, NexDateTime.FromCalendar(0, 0, 1, 0, 0, 0).Value); // день
        Assert.Equal(1ul << 22, NexDateTime.FromCalendar(0, 1, 0, 0, 0, 0).Value); // месяц
        Assert.Equal(1ul << 26, NexDateTime.FromCalendar(1, 0, 0, 0, 0, 0).Value); // год
    }

    [Fact]
    public void Year_UsesThirtyEightBits()
    {
        // Год занимает биты 26-63, то есть 38 бит, и не усекается ни при упаковке, ни при чтении.
        const int year = 1 << 30;

        Assert.Equal((long)year, NexDateTime.FromCalendar(year, 0, 0, 0, 0, 0).Year);

        // Весь диапазон поля доступен через параметр года.
        const long wideYear = (1L << 38) - 1;

        Assert.Equal(wideYear, NexDateTime.FromCalendar(wideYear, 0, 0, 0, 0, 0).Year);
    }

    [Fact]
    public void FromCalendar_DoesNotMaskFields()
    {
        // 64 секунды не усекаются: бит 6 переходит в младший бит минут.
        var value = NexDateTime.FromCalendar(0, 0, 0, 0, 0, 64);

        Assert.Equal(0, value.Second);
        Assert.Equal(1, value.Minute);
    }

    [Fact]
    public void WriteDateTime_WritesLittleEndianU64()
    {
        var writer = TestSupport.CreateWriter();

        writer.WriteDateTime(new NexDateTime(Packed2026_12_31_23_59_58));

        // Байты числа 0x0000001FAB3F7EFA от младшего к старшему.
        Assert.Equal(
            TestSupport.Bytes(0xFA, 0x7E, 0x3F, 0xAB, 0x1F, 0x00, 0x00, 0x00),
            writer.ToArray());
    }

    [Fact]
    public void DateTime_RoundTripsThroughStream()
    {
        var expected = NexDateTime.FromCalendar(2026, 12, 31, 23, 59, 58);
        var reader = TestSupport.WriteThenRead(writer => writer.WriteDateTime(expected));

        Assert.Equal(expected, new NexDateTime(reader.ReadDateTime()));
    }

    [Fact]
    public void UtcNow_ReturnsCurrentUtcTime()
    {
        var before = DateTime.UtcNow;

        var value = NexDateTime.UtcNow();

        var after = DateTime.UtcNow;
        var actual = new DateTime((int)value.Year, value.Month, value.Day, value.Hour, value.Minute, value.Second, DateTimeKind.Utc);

        // Текущее время попадает в интервал между двумя замерами с точностью до целых секунд.
        Assert.InRange(actual, before.AddSeconds(-1), after.AddSeconds(1));
    }

    [Fact]
    public void Equality_IsByValue()
    {
        Assert.Equal(new NexDateTime(5), new NexDateTime(5));
        Assert.NotEqual(new NexDateTime(5), new NexDateTime(6));
    }
}
